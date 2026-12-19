using System;
using System.Threading;
using System.Windows.Forms;

namespace KjanGamma
{
    internal static class Program
    {
        private const string MutexName = "kjan-gamma.single-instance";
        private const string ShowEventName = "kjan-gamma.show-window";

        [STAThread]
        private static void Main(string[] args)
        {
            using var mutex = new Mutex(true, MutexName, out bool isFirstInstance);
            using var showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowEventName);

            if (!isFirstInstance)
            {
                // Already running in the tray: ask that copy to show its window.
                showEvent.Set();
                return;
            }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.ThreadException += (_, e) =>
                MessageBox.Show(e.Exception.Message, "kjan-gamma", MessageBoxButtons.OK, MessageBoxIcon.Warning);

            bool startHidden = Array.Exists(args, a => string.Equals(a, "--tray", StringComparison.OrdinalIgnoreCase));

            using var form = new MainForm(startHidden);
            var wait = ThreadPool.RegisterWaitForSingleObject(
                showEvent, (_, _) => form.RequestShowFromAnotherInstance(), null, Timeout.Infinite, false);

            Application.Run(form);

            wait.Unregister(null);
            GC.KeepAlive(mutex);
        }
    }
}
