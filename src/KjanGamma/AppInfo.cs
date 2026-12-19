using System.Drawing;
using System.Reflection;
using System.Windows.Forms;

namespace KjanGamma
{
    internal static class AppInfo
    {
        public static readonly string Version = GetVersion();

        private static string GetVersion()
        {
            string v = typeof(AppInfo).Assembly
                .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "dev";
            int plus = v.IndexOf('+'); // the SDK appends "+<commit>"
            return plus >= 0 ? v.Substring(0, plus) : v;
        }
    }

    internal static class AppIcons
    {
        private const string ResourceName = "KjanGamma.app.ico";

        public static readonly Icon Window = Load(null);
        public static readonly Icon Tray = Load(SystemInformation.SmallIconSize);

        private static Icon Load(Size? size)
        {
            using var stream = typeof(AppIcons).Assembly.GetManifestResourceStream(ResourceName);
            if (stream == null) return SystemIcons.Application;
            return size.HasValue ? new Icon(stream, size.Value) : new Icon(stream);
        }
    }
}
