using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using Microsoft.Win32;

namespace KjanGamma
{
    /// <summary>
    /// The settings window. It also owns the tray icon and keeps the ramps applied,
    /// so it lives (hidden) for as long as the app runs.
    /// </summary>
    internal sealed class MainForm : Form
    {
        private const int EnforceIntervalMs = 3000; // how often to check that nothing reset our ramps
        private const int RefreshDelayMs = 1500;    // let displays settle after a change or resume
        private const int SaveDelayMs = 600;

        private readonly AppSettings settings;
        private readonly Dictionary<string, ushort[]> originalRamps = new Dictionary<string, ushort[]>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> modifiedScreens = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, Label> statusLabels = new Dictionary<string, Label>(StringComparer.OrdinalIgnoreCase);
        private List<DisplayInfo> displays = new List<DisplayInfo>();

        private readonly float dpiScale;
        private readonly Font headerFont;
        private readonly NotifyIcon tray;
        private readonly ToolStripMenuItem trayEnabledItem;
        private readonly FlowLayoutPanel screensPanel;
        private readonly CheckBox enabledBox;
        private readonly CheckBox startupBox;
        private readonly Timer enforceTimer;
        private readonly Timer refreshTimer;
        private readonly Timer saveTimer;

        private bool allowVisible;
        private bool exiting;
        private bool trayHintShown;
        private bool syncingSliders;

        public MainForm(bool startHidden)
        {
            allowVisible = !startHidden;
            settings = AppSettings.Load();
            using (var g = Graphics.FromHwnd(IntPtr.Zero)) dpiScale = g.DpiX / 96f;

            Text = "kjan-gamma " + AppInfo.Version;
            Icon = AppIcons.Window;
            Font = SystemFonts.MessageBoxFont;
            headerFont = new Font(Font, FontStyle.Bold);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            StartPosition = FormStartPosition.CenterScreen;
            Padding = new Padding(Px(12));

            var root = NewColumn();
            root.Location = new Point(Px(12), Px(12));

            screensPanel = NewColumn();
            root.Controls.Add(screensPanel);

            var options = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Margin = new Padding(0, Px(4), 0, 0),
            };
            enabledBox = new CheckBox { Text = "Enabled", AutoSize = true, Checked = settings.Enabled, Margin = new Padding(3, Px(6), Px(12), 3) };
            enabledBox.CheckedChanged += (_, _) => SetEnabled(enabledBox.Checked);
            startupBox = new CheckBox { Text = "Start with Windows", AutoSize = true, Checked = StartupRegistration.IsEnabled, Margin = new Padding(3, Px(6), Px(12), 3) };
            startupBox.CheckedChanged += (_, _) => OnStartupToggled();
            var identifyButton = new Button { Text = "Identify screens", AutoSize = true };
            identifyButton.Click += (_, _) => IdentifyOverlay.Show(displays, dpiScale);
            var resetAllButton = new Button { Text = "Reset all", AutoSize = true };
            resetAllButton.Click += (_, _) => ResetAll();
            options.Controls.AddRange(new Control[] { enabledBox, startupBox, identifyButton, resetAllButton });
            root.Controls.Add(options);

            root.Controls.Add(new Label
            {
                Text = "Closing this window keeps kjan-gamma running in the tray. Right-click the tray icon to exit.",
                AutoSize = true,
                MaximumSize = new Size(Px(470), 0),
                ForeColor = SystemColors.GrayText,
                Margin = new Padding(3, Px(8), 3, 0),
            });
            Controls.Add(root);

            var menu = new ContextMenuStrip();
            menu.Items.Add("Open", null, (_, _) => ShowWindow());
            trayEnabledItem = new ToolStripMenuItem("Enabled") { CheckOnClick = true, Checked = settings.Enabled };
            trayEnabledItem.CheckedChanged += (_, _) => SetEnabled(trayEnabledItem.Checked);
            menu.Items.Add(trayEnabledItem);
            menu.Items.Add("Reset all screens", null, (_, _) => ResetAll());
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Exit", null, (_, _) => ExitApp());

            tray = new NotifyIcon { Icon = AppIcons.Tray, ContextMenuStrip = menu, Visible = true };
            tray.MouseClick += (_, e) =>
            {
                if (e.Button == MouseButtons.Left) ToggleWindow();
            };

            enforceTimer = new Timer { Interval = EnforceIntervalMs };
            enforceTimer.Tick += (_, _) => EnforceRamps();
            refreshTimer = new Timer { Interval = RefreshDelayMs };
            refreshTimer.Tick += (_, _) =>
            {
                refreshTimer.Stop();
                RefreshDisplays();
            };
            saveTimer = new Timer { Interval = SaveDelayMs };
            saveTimer.Tick += (_, _) =>
            {
                saveTimer.Stop();
                settings.Save();
            };

            // If the exe was moved since "Start with Windows" was ticked, point the entry at this copy.
            if (StartupRegistration.IsEnabled) StartupRegistration.TrySet(true);

            screensPanel.Enabled = settings.Enabled;
            UpdateTrayText();
            RefreshDisplays();
            enforceTimer.Start();

            SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;
            SystemEvents.PowerModeChanged += OnPowerModeChanged;
            SystemEvents.SessionSwitch += OnSessionSwitch;
        }

        // ---- Applying ramps -------------------------------------------------

        private void RefreshDisplays()
        {
            displays = DisplayInfo.Detect();

            foreach (var d in displays)
            {
                if (originalRamps.ContainsKey(d.Key)) continue;

                // Remember the ramp the screen had before it was modified (for example a color
                // calibration), so it can be restored on reset or exit.
                var current = GammaRamp.Read(d.DeviceName);
                var adjustment = settings.Get(d.Key);
                bool leftOverFromLastRun = current != null && !adjustment.IsDefault
                    && GammaRamp.RoughlyEqual(current, GammaRamp.Build(adjustment));
                originalRamps[d.Key] = current == null || leftOverFromLastRun ? GammaRamp.Identity() : current;
            }

            RebuildScreensUi();
            foreach (var d in displays) ApplyAndReport(d);
        }

        /// <returns>False if Windows rejected the ramp for the screen's current settings.</returns>
        private bool Apply(DisplayInfo d)
        {
            var adjustment = settings.Get(d.Key);

            if (settings.Enabled && !adjustment.IsDefault)
            {
                if (!GammaRamp.Write(d.DeviceName, GammaRamp.Build(adjustment))) return false;
                modifiedScreens.Add(d.Key);
            }
            else if (modifiedScreens.Remove(d.Key) && originalRamps.TryGetValue(d.Key, out var original))
            {
                GammaRamp.Write(d.DeviceName, original);
            }
            return true;
        }

        private void ApplyAndReport(DisplayInfo d)
        {
            bool ok = Apply(d);
            SetStatus(d, ok ? null : "Windows rejected this setting.", isError: true);
        }

        /// <summary>
        /// Moves one setting from <paramref name="from"/> towards <paramref name="to"/> and applies it.
        /// Windows refuses ramps that are too far from linear, so if <paramref name="to"/> is refused,
        /// this settles on the furthest value in between that Windows accepts.
        /// </summary>
        /// <returns>The value that is now in effect.</returns>
        private int ApplyWithinLimit(DisplayInfo d, int from, int to, Action<int> set)
        {
            set(to);
            if (Apply(d)) return to;

            int good = from, bad = to;
            while (Math.Abs(bad - good) > 1)
            {
                int mid = good + (bad - good) / 2;
                set(mid);
                if (Apply(d)) good = mid;
                else bad = mid;
            }
            set(good);
            Apply(d);
            return good;
        }

        private void SetStatus(DisplayInfo d, string text, bool isError)
        {
            if (!statusLabels.TryGetValue(d.Key, out var label)) return;
            label.Text = text ?? "";
            label.ForeColor = isError ? Color.Firebrick : SystemColors.GrayText;
        }

        /// <summary>Windows, games and Night Light can replace our ramps; put them back.</summary>
        private void EnforceRamps()
        {
            if (!settings.Enabled) return;
            foreach (var d in displays)
            {
                var adjustment = settings.Get(d.Key);
                if (adjustment.IsDefault) continue;
                var current = GammaRamp.Read(d.DeviceName);
                if (current != null && !GammaRamp.RoughlyEqual(current, GammaRamp.Build(adjustment))) ApplyAndReport(d);
            }
        }

        private void RestoreAll()
        {
            foreach (var d in displays)
            {
                if (modifiedScreens.Remove(d.Key) && originalRamps.TryGetValue(d.Key, out var original))
                    GammaRamp.Write(d.DeviceName, original);
            }
        }

        private void SetEnabled(bool value)
        {
            if (settings.Enabled != value)
            {
                settings.Enabled = value;
                foreach (var d in displays) ApplyAndReport(d);
                ScheduleSave();
            }
            enabledBox.Checked = value;
            trayEnabledItem.Checked = value;
            screensPanel.Enabled = value;
            UpdateTrayText();
        }

        private void ResetAll()
        {
            settings.ResetAll();
            RebuildScreensUi();
            foreach (var d in displays) ApplyAndReport(d);
            ScheduleSave();
        }

        private void ScheduleSave()
        {
            saveTimer.Stop();
            saveTimer.Start();
        }

        // ---- UI -------------------------------------------------------------

        private void RebuildScreensUi()
        {
            screensPanel.SuspendLayout();
            foreach (var c in screensPanel.Controls.Cast<Control>().ToList()) c.Dispose();
            statusLabels.Clear();

            foreach (var d in displays) screensPanel.Controls.Add(BuildScreenSection(d));
            if (displays.Count == 0) screensPanel.Controls.Add(new Label { Text = "No screens found.", AutoSize = true });

            screensPanel.ResumeLayout();
        }

        private Control BuildScreenSection(DisplayInfo d)
        {
            var adjustment = settings.Get(d.Key);
            var table = new TableLayoutPanel
            {
                ColumnCount = 3,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Margin = new Padding(0, 0, 0, Px(12)),
            };
            for (int i = 0; i < 3; i++) table.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

            var header = new Label { Text = d.Label, AutoSize = true, Font = headerFont, Margin = new Padding(3, 0, 3, Px(2)) };
            table.Controls.Add(header);
            table.SetColumnSpan(header, 3);

            // Displayed and typed values relate to slider steps by stepsPerUnit:
            // gamma "1.25" is step 125, brightness "+10" is step 10, contrast "110%" is step 110.
            var gamma = AddSliderRow(table, d, "Gamma", 30, 300, 100, Steps(adjustment.Gamma),
                v => (v / 100.0).ToString("0.00"),
                v => adjustment.Gamma = v / 100.0);
            var brightness = AddSliderRow(table, d, "Brightness", -50, 50, 1, Steps(adjustment.Brightness),
                v => v > 0 ? "+" + v : v.ToString(),
                v => adjustment.Brightness = v / 100.0);
            var contrast = AddSliderRow(table, d, "Contrast", 50, 150, 1, Steps(adjustment.Contrast),
                v => v + "%",
                v => adjustment.Contrast = v / 100.0);

            var footer = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = false, Margin = Padding.Empty };
            var reset = new Button { Text = "Reset", AutoSize = true };
            reset.Click += (_, _) =>
            {
                // Reset all three together: resetting them one by one could pass through a
                // combination Windows refuses.
                adjustment.Reset();
                SetSlidersSilently(() =>
                {
                    gamma.Value = 100;
                    brightness.Value = 0;
                    contrast.Value = 100;
                });
                ApplyAndReport(d);
                ScheduleSave();
            };
            var status = new Label
            {
                AutoSize = true,
                MaximumSize = new Size(Px(380), 0),
                ForeColor = Color.Firebrick,
                Margin = new Padding(Px(6), Px(4), 0, 0),
            };
            statusLabels[d.Key] = status;
            footer.Controls.Add(reset);
            footer.Controls.Add(status);
            table.Controls.Add(footer);
            table.SetColumnSpan(footer, 3);

            return table;
        }

        /// <summary>
        /// Adds a label, a slider and a value box. The value box shows the current value and also
        /// accepts a typed value, applied on Enter or when the box loses focus (Esc cancels).
        /// </summary>
        /// <param name="stepsPerUnit">Slider steps per unit of the displayed value (100 for gamma).</param>
        private TrackBar AddSliderRow(TableLayoutPanel table, DisplayInfo d, string name, int min, int max, int stepsPerUnit,
            int value, Func<int, string> format, Action<int> set)
        {
            var label = new Label { Text = name, AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(3, 0, Px(8), 0) };
            var bar = new TrackBar
            {
                Minimum = min,
                Maximum = max,
                Value = Math.Max(min, Math.Min(max, value)),
                TickStyle = TickStyle.None,
                AutoSize = false,
                Size = new Size(Px(320), Px(28)),
                SmallChange = 1,
                LargeChange = 5,
                Anchor = AnchorStyles.Left,
            };
            var valueBox = new TextBox
            {
                Text = format(bar.Value),
                Width = Px(56),
                TextAlign = HorizontalAlignment.Right,
                Anchor = AnchorStyles.Left,
            };
            int accepted = bar.Value;
            bar.ValueChanged += (_, _) =>
            {
                if (!syncingSliders)
                {
                    int result = ApplyWithinLimit(d, accepted, bar.Value, set);
                    bool limited = result != bar.Value;
                    if (limited) SetSlidersSilently(() => bar.Value = result);
                    SetStatus(d, limited ? "Limit reached" : null, isError: false);
                    ScheduleSave();
                }
                accepted = bar.Value;
                valueBox.Text = format(bar.Value);
            };

            void CommitTyped()
            {
                if (!TryParseTyped(valueBox.Text, stepsPerUnit, out int requested))
                {
                    valueBox.Text = format(bar.Value);
                    SetStatus(d, $"{name}: enter a number from {format(min)} to {format(max)}.", isError: true);
                    return;
                }

                int clamped = Math.Max(min, Math.Min(max, requested));
                bool changed = clamped != bar.Value;
                // Setting Value runs the ValueChanged handler above, which applies the value
                // (stopping at the Windows limit), reports it and saves.
                if (changed) bar.Value = clamped;
                else valueBox.Text = format(bar.Value);

                if (clamped != requested && bar.Value == clamped)
                    SetStatus(d, $"{name} range is {format(min)} to {format(max)}.", isError: false);
                else if (!changed)
                    SetStatus(d, null, isError: false);
            }

            valueBox.KeyDown += (_, e) =>
            {
                if (e.KeyCode == Keys.Enter)
                {
                    CommitTyped();
                    valueBox.SelectAll();
                    e.SuppressKeyPress = true; // no "ding"
                }
                else if (e.KeyCode == Keys.Escape)
                {
                    valueBox.Text = format(bar.Value);
                    valueBox.SelectAll();
                    e.SuppressKeyPress = true;
                }
            };
            valueBox.Leave += (_, _) =>
            {
                if (valueBox.Text != format(bar.Value)) CommitTyped();
            };

            table.Controls.Add(label);
            table.Controls.Add(bar);
            table.Controls.Add(valueBox);
            return bar;
        }

        /// <summary>
        /// Parses a typed value such as "1.25", "1,25", "+10", "-5" or "110%" into slider steps.
        /// Both "." and "," are accepted as the decimal separator.
        /// </summary>
        private static bool TryParseTyped(string text, int stepsPerUnit, out int steps)
        {
            steps = 0;
            string s = (text ?? "").Trim().TrimEnd('%').Trim().Replace(',', '.');
            if (!double.TryParse(s, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingWhite | NumberStyles.AllowTrailingWhite,
                    CultureInfo.InvariantCulture, out double v))
                return false;
            double scaled = Math.Round(v * stepsPerUnit);
            if (double.IsNaN(scaled) || scaled > int.MaxValue || scaled < int.MinValue) return false;
            steps = (int)scaled;
            return true;
        }

        /// <summary>Moves sliders in code without applying anything.</summary>
        private void SetSlidersSilently(Action change)
        {
            syncingSliders = true;
            try { change(); }
            finally { syncingSliders = false; }
        }

        private void OnStartupToggled()
        {
            if (StartupRegistration.TrySet(startupBox.Checked)) return;
            MessageBox.Show(this, "Could not change the Windows startup setting.", "kjan-gamma",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            startupBox.Checked = StartupRegistration.IsEnabled;
        }

        private void UpdateTrayText() =>
            tray.Text = settings.Enabled ? "kjan-gamma" : "kjan-gamma (paused)";

        private FlowLayoutPanel NewColumn() => new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Margin = Padding.Empty,
        };

        private int Px(int logicalPixels) => (int)Math.Round(logicalPixels * dpiScale);

        private static int Steps(double v) => (int)Math.Round(v * 100);

        // ---- Window, tray and lifetime -------------------------------------

        protected override void SetVisibleCore(bool value)
        {
            // When started with --tray, stay hidden but still create the handle so the
            // app can receive messages and be shown later.
            if (!allowVisible)
            {
                value = false;
                if (!IsHandleCreated) CreateHandle();
            }
            base.SetVisibleCore(value);
        }

        private void ShowWindow()
        {
            allowVisible = true;
            Show();
            if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
            Activate();
        }

        private void ToggleWindow()
        {
            if (Visible) Hide();
            else ShowWindow();
        }

        public void RequestShowFromAnotherInstance()
        {
            if (IsHandleCreated && !IsDisposed) BeginInvoke(new Action(ShowWindow));
        }

        private void ExitApp()
        {
            exiting = true;
            Application.Exit();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!exiting && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                Hide();
                if (!trayHintShown)
                {
                    trayHintShown = true;
                    tray.ShowBalloonTip(3000, "kjan-gamma is still running",
                        "Click the tray icon to open it again. Right-click it to exit.", ToolTipIcon.Info);
                }
                return;
            }
            base.OnFormClosing(e);
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
            SystemEvents.PowerModeChanged -= OnPowerModeChanged;
            SystemEvents.SessionSwitch -= OnSessionSwitch;
            enforceTimer.Stop();
            refreshTimer.Stop();
            saveTimer.Stop();

            settings.Save();
            RestoreAll();
            tray.Visible = false;
            tray.Dispose();
            base.OnFormClosed(e);
        }

        // SystemEvents can arrive on another thread, so hop to the UI thread.
        private void OnDisplaySettingsChanged(object sender, EventArgs e) => ScheduleRefresh();

        private void OnPowerModeChanged(object sender, PowerModeChangedEventArgs e)
        {
            if (e.Mode == PowerModes.Resume) ScheduleRefresh();
        }

        private void OnSessionSwitch(object sender, SessionSwitchEventArgs e)
        {
            if (e.Reason is SessionSwitchReason.SessionUnlock or SessionSwitchReason.SessionLogon or SessionSwitchReason.ConsoleConnect)
                ScheduleRefresh();
        }

        private void ScheduleRefresh()
        {
            if (!IsHandleCreated || IsDisposed) return;
            BeginInvoke(new Action(() =>
            {
                refreshTimer.Stop();
                refreshTimer.Start();
            }));
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                enforceTimer?.Dispose();
                refreshTimer?.Dispose();
                saveTimer?.Dispose();
                headerFont?.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
