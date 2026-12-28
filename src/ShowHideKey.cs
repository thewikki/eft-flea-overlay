using System;
using System.Runtime.InteropServices;
using System.Windows.Input;
using System.Windows.Interop;

namespace TarkovOverlay
{
    // The optional key that shows and hides the map. Windows reports it, so nothing listens to the keyboard,
    // and other programs do not get this key while the overlay runs.
    public sealed class ShowHideKey : IDisposable
    {
        private const int WM_HOTKEY = 0x0312;
        private const uint MOD_NOREPEAT = 0x4000;
        private const int Id = 9000;

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);
        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        private readonly HwndSource _window;
        private readonly Action _pressed;
        private bool _on;

        public ShowHideKey(Action pressed)
        {
            _pressed = pressed;
            HwndSourceParameters p = new HwndSourceParameters("EFT overlay key") { ParentWindow = new IntPtr(-3), WindowStyle = 0 }; // Only gets messages
            _window = new HwndSource(p);
            _window.AddHook(OnMessage);
        }

        public IntPtr Handle { get { return _window.Handle; } }

        // False when another program already has the key. An empty name turns it off
        public bool Set(string name)
        {
            if (_on) UnregisterHotKey(_window.Handle, Id);
            _on = false;
            if (string.IsNullOrEmpty(name)) return true;
            foreach (Key key in Enum.GetValues(typeof(Key)))
            {
                if (ScreenshotKey.NameOf(key) != name) continue;
                _on = RegisterHotKey(_window.Handle, Id, MOD_NOREPEAT, (uint)KeyInterop.VirtualKeyFromKey(key));
                break;
            }
            return _on;
        }

        private IntPtr OnMessage(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == WM_HOTKEY && wParam.ToInt32() == Id && _on)
            {
                handled = true;
                _pressed();
            }
            return IntPtr.Zero;
        }

        public void Dispose()
        {
            Set(null);
            _window.Dispose();
        }
    }
}
