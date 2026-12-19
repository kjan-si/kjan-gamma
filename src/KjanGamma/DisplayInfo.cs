using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Management;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace KjanGamma
{
    internal sealed class DisplayInfo
    {
        /// <summary>GDI device name such as <c>\\.\DISPLAY1</c>. Can change between sessions.</summary>
        public string DeviceName { get; private set; }

        /// <summary>Stable id of the physical monitor, used to remember its settings.</summary>
        public string Key { get; private set; }

        public string Name { get; private set; }
        public Rectangle Bounds { get; private set; }
        public bool Primary { get; private set; }

        /// <summary>1-based number, counted left to right.</summary>
        public int Number { get; private set; }

        public string Label =>
            $"Screen {Number}: {Name}  ·  {Bounds.Width}×{Bounds.Height}{(Primary ? "  ·  main" : "")}";

        public static List<DisplayInfo> Detect()
        {
            var friendlyNames = LoadFriendlyNames();
            var result = new List<DisplayInfo>();

            foreach (var screen in Screen.AllScreens.OrderBy(s => s.Bounds.Left).ThenBy(s => s.Bounds.Top))
            {
                string deviceName = screen.DeviceName.TrimEnd('\0');

                var dd = new Native.DISPLAY_DEVICE { cb = Marshal.SizeOf<Native.DISPLAY_DEVICE>() };
                string instanceId = null;
                string deviceString = null;
                if (Native.EnumDisplayDevices(deviceName, 0, ref dd, Native.EDD_GET_DEVICE_INTERFACE_NAME))
                {
                    instanceId = InterfaceNameToInstanceId(dd.DeviceID);
                    deviceString = dd.DeviceString;
                }

                string name = null;
                if (instanceId != null)
                {
                    name = friendlyNames
                        .Where(kv => kv.Key.StartsWith(instanceId, StringComparison.OrdinalIgnoreCase))
                        .Select(kv => kv.Value)
                        .FirstOrDefault();
                }
                if (name == null)
                {
                    string model = instanceId?.Split('\\').ElementAtOrDefault(1);
                    name = string.IsNullOrWhiteSpace(deviceString) ? "Display" : deviceString;
                    if (!string.IsNullOrEmpty(model)) name += $" ({model})";
                }

                result.Add(new DisplayInfo
                {
                    DeviceName = deviceName,
                    Key = instanceId ?? deviceName,
                    Name = name,
                    Bounds = screen.Bounds,
                    Primary = screen.Primary,
                    Number = result.Count + 1,
                });
            }

            return result;
        }

        /// <summary>
        /// Turns <c>\\?\DISPLAY#DEL40F3#5&amp;2b3c&amp;0&amp;UID4353#{e6f07b5f-...}</c>
        /// into <c>DISPLAY\DEL40F3\5&amp;2b3c&amp;0&amp;UID4353</c>, the form WMI uses.
        /// </summary>
        private static string InterfaceNameToInstanceId(string interfaceName)
        {
            if (string.IsNullOrEmpty(interfaceName)) return null;
            string s = interfaceName;
            if (s.StartsWith(@"\\?\", StringComparison.Ordinal)) s = s.Substring(4);
            int guid = s.IndexOf("#{", StringComparison.Ordinal);
            if (guid >= 0) s = s.Substring(0, guid);
            s = s.Replace('#', '\\');
            return s.Length > 0 ? s : null;
        }

        /// <summary>Monitor model names from EDID, keyed by WMI instance name.</summary>
        private static Dictionary<string, string> LoadFriendlyNames()
        {
            var names = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                using var searcher = new ManagementObjectSearcher(@"root\wmi", "SELECT InstanceName, UserFriendlyName FROM WmiMonitorID");
                foreach (ManagementObject mo in searcher.Get())
                {
                    using (mo)
                    {
                        if (mo["InstanceName"] is string instance && mo["UserFriendlyName"] is ushort[] codes)
                        {
                            string name = new string(codes.TakeWhile(c => c != 0).Select(c => (char)c).ToArray()).Trim();
                            if (name.Length > 0) names[instance] = name;
                        }
                    }
                }
            }
            catch (Exception)
            {
                // Names are only cosmetic; fall back to the generic device string.
            }
            return names;
        }
    }
}
