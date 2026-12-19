using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace KjanGamma
{
    /// <summary>Briefly shows each screen's number in the middle of that screen.</summary>
    internal static class IdentifyOverlay
    {
        public static void Show(IEnumerable<DisplayInfo> displays, float dpiScale)
        {
            int size = (int)(180 * dpiScale);
            foreach (var d in displays)
            {
                var form = new OverlayForm
                {
                    FormBorderStyle = FormBorderStyle.None,
                    StartPosition = FormStartPosition.Manual,
                    ShowInTaskbar = false,
                    TopMost = true,
                    BackColor = Color.FromArgb(32, 32, 36),
                    Opacity = 0.92,
                    Bounds = new Rectangle(
                        d.Bounds.Left + (d.Bounds.Width - size) / 2,
                        d.Bounds.Top + (d.Bounds.Height - size) / 2,
                        size, size),
                };
                var font = new Font("Segoe UI", 64f, FontStyle.Bold);
                var label = new Label
                {
                    Text = d.Number.ToString(),
                    Dock = DockStyle.Fill,
                    TextAlign = ContentAlignment.MiddleCenter,
                    ForeColor = Color.White,
                    Font = font,
                };
                form.Controls.Add(label);

                var timer = new Timer { Interval = 2500 };
                timer.Tick += (_, _) => form.Close();
                label.Click += (_, _) => form.Close();
                form.FormClosed += (_, _) =>
                {
                    timer.Dispose();
                    font.Dispose();
                };

                form.Show();
                timer.Start();
            }
        }

        private sealed class OverlayForm : Form
        {
            protected override bool ShowWithoutActivation => true;
        }
    }
}
