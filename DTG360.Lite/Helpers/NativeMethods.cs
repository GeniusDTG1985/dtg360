using System;
using System.Runtime.InteropServices;

namespace DTG360.Lite.Helpers
{
    public static class NativeMethods
    {
        [StructLayout(LayoutKind.Sequential)]
        struct LASTINPUTINFO
        {
            public static readonly int SizeOf = Marshal.SizeOf(typeof(LASTINPUTINFO));
            [MarshalAs(UnmanagedType.U4)]
            public UInt32 cbSize;
            [MarshalAs(UnmanagedType.U4)]
            public UInt32 dwTime;
        }

        [DllImport("user32.dll")]
        static extern bool GetLastInputInfo(ref LASTINPUTINFO plii);

        /// <summary>
        /// Gets the idle time in milliseconds.
        /// </summary>
        public static uint GetIdleTime()
        {
            LASTINPUTINFO lastInPut = new LASTINPUTINFO();
            lastInPut.cbSize = (uint)System.Runtime.InteropServices.Marshal.SizeOf(lastInPut);
            GetLastInputInfo(ref lastInPut);

            // Use TickCount64 to avoid 32-bit wrap after ~24.8 days of uptime.
            // LASTINPUTINFO.dwTime is still 32-bit, so mask TickCount64 to compare correctly.
            long currentTick = Environment.TickCount64;
            long lastInputTick = lastInPut.dwTime;

            // Handle the 32-bit wrap of dwTime relative to the 64-bit tick
            long diff = (currentTick & 0xFFFFFFFF) - lastInputTick;
            if (diff < 0) diff += 0x100000000L; // wrapped

            return (uint)Math.Min(diff, uint.MaxValue);
        }
    }
}
