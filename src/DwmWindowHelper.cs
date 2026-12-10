using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace LuckyStrikeCleanUp
{
    public static class DwmWindowHelper
    {
        private const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
        private const int DWMWCP_ROUND = 2;
        private const int WM_GETMINMAXINFO = 0x0024;
        private const uint MONITOR_DEFAULTTONEAREST = 0x00000002;

        [StructLayout(LayoutKind.Sequential)]
        private struct POINT
        {
            public int x;
            public int y;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MINMAXINFO
        {
            public POINT ptReserved;
            public POINT ptMaxSize;
            public POINT ptMaxPosition;
            public POINT ptMinTrackSize;
            public POINT ptMaxTrackSize;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
        private struct MONITORINFO
        {
            public int cbSize;
            public RECT rcMonitor;
            public RECT rcWork;
            public uint dwFlags;
        }

        [DllImport("dwmapi.dll", PreserveSig = true)]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        [DllImport("user32.dll")]
        private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint dwFlags);

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFO lpmi);

        public static void ApplyRoundedCorners(Window window)
        {
            if (window == null) return;
            window.SourceInitialized += delegate
            {
                try
                {
                    IntPtr hwnd = new WindowInteropHelper(window).Handle;
                    if (hwnd != IntPtr.Zero)
                    {
                        int cornerPref = DWMWCP_ROUND;
                        DwmSetWindowAttribute(hwnd, DWMWA_WINDOW_CORNER_PREFERENCE, ref cornerPref, sizeof(int));
                    }
                }
                catch { }
            };
        }

        public static void AttachMinMaxInfoHook(Window window)
        {
            if (window == null) return;
            window.SourceInitialized += delegate
            {
                try
                {
                    IntPtr hwnd = new WindowInteropHelper(window).Handle;
                    if (hwnd == IntPtr.Zero) return;
                    HwndSource src = HwndSource.FromHwnd(hwnd);
                    if (src != null)
                    {
                        src.AddHook(delegate(IntPtr h, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
                        {
                            if (msg == WM_GETMINMAXINFO)
                            {
                                HandleGetMinMaxInfo(window, h, lParam);
                                handled = true;
                            }
                            return IntPtr.Zero;
                        });
                    }
                }
                catch { }
            };
        }

        private static void HandleGetMinMaxInfo(Window window, IntPtr hwnd, IntPtr lParam)
        {
            try
            {
                var mmi = (MINMAXINFO)Marshal.PtrToStructure(lParam, typeof(MINMAXINFO));
                IntPtr monitor = MonitorFromWindow(hwnd, MONITOR_DEFAULTTONEAREST);
                if (monitor != IntPtr.Zero)
                {
                    var monitorInfo = new MONITORINFO();
                    monitorInfo.cbSize = Marshal.SizeOf(typeof(MONITORINFO));
                    if (GetMonitorInfo(monitor, ref monitorInfo))
                    {
                        RECT rcWork = monitorInfo.rcWork;
                        RECT rcMonitor = monitorInfo.rcMonitor;
                        mmi.ptMaxPosition.x = Math.Abs(rcWork.Left - rcMonitor.Left);
                        mmi.ptMaxPosition.y = Math.Abs(rcWork.Top - rcMonitor.Top);
                        mmi.ptMaxSize.x = Math.Abs(rcWork.Right - rcWork.Left);
                        mmi.ptMaxSize.y = Math.Abs(rcWork.Bottom - rcWork.Top);
                    }
                }

                double dpiX = 1.0;
                double dpiY = 1.0;
                PresentationSource source = PresentationSource.FromVisual(window);
                if (source != null && source.CompositionTarget != null)
                {
                    dpiX = source.CompositionTarget.TransformToDevice.M11;
                    dpiY = source.CompositionTarget.TransformToDevice.M22;
                }
                if (window.MinWidth > 0) mmi.ptMinTrackSize.x = (int)Math.Ceiling(window.MinWidth * dpiX);
                if (window.MinHeight > 0) mmi.ptMinTrackSize.y = (int)Math.Ceiling(window.MinHeight * dpiY);

                Marshal.StructureToPtr(mmi, lParam, true);
            }
            catch { }
        }
    }
}
