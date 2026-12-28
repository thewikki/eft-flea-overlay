using System;
using System.Threading;
using System.Windows;

namespace TarkovOverlay
{
    public static class Program
    {
        private static void LogError(Exception ex)
        {
            try
            {
                string path = System.IO.Path.Combine(StateStore.GetFolder(), "errors.txt");
                if (System.IO.File.Exists(path) && new System.IO.FileInfo(path).Length > 200000) System.IO.File.Delete(path);
                System.IO.File.AppendAllText(path, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " " + ex + "\r\n\r\n");
            }
            catch { }
        }

        [STAThread]
        public static void Main(string[] args)
        {
            // The API uses '.' decimals; without this, comma-decimal Windows regions read 12.5 as 125
            System.Globalization.CultureInfo.DefaultThreadCurrentCulture = System.Globalization.CultureInfo.InvariantCulture;
            Thread.CurrentThread.CurrentCulture = System.Globalization.CultureInfo.InvariantCulture;

            // A plain double-click opens the map; --show-map from older shortcuts still works
            bool showMap = args == null || Array.IndexOf(args, "--tray") < 0;

            bool createdNew;
            using (Mutex mutex = new Mutex(true, "EFT_Flea_Cursor_Overlay_SingleInstance_v2", out createdNew))
            {
                if (!createdNew)
                {
                    MessageBox.Show(
                        "EFT Flea Cursor Overlay is already running.\n\nDouble-click the gold ₽ icon beside the clock to show the map.",
                        "EFT Flea Cursor Overlay",
                        MessageBoxButton.OK,
                        MessageBoxImage.Information);
                    return;
                }

                try
                {
                    Application app = new Application();
                    app.ShutdownMode = ShutdownMode.OnMainWindowClose;
                    OverlayWindow window = new OverlayWindow(showMap);
                    app.DispatcherUnhandledException += delegate(object s, System.Windows.Threading.DispatcherUnhandledExceptionEventArgs e)
                    {
                        if (!window.IsLoaded) return; // Could not start: shown below
                        LogError(e.Exception);
                        e.Handled = true; // One failed click should not close the map in the middle of a raid
                    };
                    app.Run(window);
                }
                catch (Exception ex)
                {
                    MessageBox.Show(
                        "Failed to start EFT Flea Cursor Overlay:\n\n" + ex.Message,
                        "EFT Flea Cursor Overlay Error",
                        MessageBoxButton.OK,
                        MessageBoxImage.Error);
                }
            }
        }
    }
}
