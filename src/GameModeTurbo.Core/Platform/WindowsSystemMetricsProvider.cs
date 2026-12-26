using System.Runtime.InteropServices;
using System.Security.Principal;
using GameModeTurbo.Core.Abstractions;
using GameModeTurbo.Core.Models;

namespace GameModeTurbo.Core.Platform;

public sealed class WindowsSystemMetricsProvider : ISystemMetricsProvider
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
    private struct MemoryStatusEx
    {
        public uint Length;
        public uint MemoryLoad;
        public ulong TotalPhys;
        public ulong AvailPhys;
        public ulong TotalPageFile;
        public ulong AvailPageFile;
        public ulong TotalVirtual;
        public ulong AvailVirtual;
        public ulong AvailExtendedVirtual;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GlobalMemoryStatusEx(ref MemoryStatusEx buffer);

    public MemorySnapshot GetMemorySnapshot()
    {
        var status = new MemoryStatusEx
        {
            Length = (uint)Marshal.SizeOf<MemoryStatusEx>()
        };

        if (!GlobalMemoryStatusEx(ref status))
        {
            return new MemorySnapshot(0, 0);
        }

        var total = status.TotalPhys > long.MaxValue ? long.MaxValue : (long)status.TotalPhys;
        var avail = status.AvailPhys > long.MaxValue ? long.MaxValue : (long)status.AvailPhys;
        return new MemorySnapshot(total, avail);
    }

    public bool IsRunningAsAdministrator()
    {
        try
        {
            using var identity = WindowsIdentity.GetCurrent();
            var principal = new WindowsPrincipal(identity);
            return principal.IsInRole(WindowsBuiltInRole.Administrator);
        }
        catch
        {
            return false;
        }
    }
}
