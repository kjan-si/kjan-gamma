using System;

namespace KjanGamma
{
    /// <summary>Builds, reads and writes the 3 x 256 gamma ramp of one display.</summary>
    internal static class GammaRamp
    {
        private const int Size = 256;

        public static ushort[] Identity() => Build(new ScreenAdjustment());

        public static ushort[] Build(ScreenAdjustment a)
        {
            var ramp = new ushort[Size * 3];
            for (int i = 0; i < Size; i++)
            {
                double v = i / (double)(Size - 1);
                v = Math.Pow(v, 1.0 / a.Gamma);
                v = (v - 0.5) * a.Contrast + 0.5 + a.Brightness;
                v = Math.Max(0.0, Math.Min(1.0, v));

                ushort value = (ushort)Math.Round(v * 65535);
                ramp[i] = ramp[i + Size] = ramp[i + 2 * Size] = value;
            }
            return ramp;
        }

        /// <param name="device">A display device name such as <c>\\.\DISPLAY1</c>.</param>
        public static ushort[] Read(string device)
        {
            IntPtr hdc = Native.CreateDC(device, null, null, IntPtr.Zero);
            if (hdc == IntPtr.Zero) return null;
            try
            {
                var ramp = new ushort[Size * 3];
                return Native.GetDeviceGammaRamp(hdc, ramp) ? ramp : null;
            }
            finally
            {
                Native.DeleteDC(hdc);
            }
        }

        /// <returns>False if the display could not be opened or Windows rejected the ramp.</returns>
        public static bool Write(string device, ushort[] ramp)
        {
            IntPtr hdc = Native.CreateDC(device, null, null, IntPtr.Zero);
            if (hdc == IntPtr.Zero) return false;
            try
            {
                return Native.SetDeviceGammaRamp(hdc, ramp);
            }
            finally
            {
                Native.DeleteDC(hdc);
            }
        }

        /// <summary>Drivers may round ramps to their own precision, so compare with some tolerance.</summary>
        public static bool RoughlyEqual(ushort[] a, ushort[] b, int tolerance = 1024)
        {
            if (a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++)
            {
                if (Math.Abs(a[i] - b[i]) > tolerance) return false;
            }
            return true;
        }
    }
}
