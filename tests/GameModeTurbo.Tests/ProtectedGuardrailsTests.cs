using GameModeTurbo.Core.Models;
using GameModeTurbo.Core.Security;

namespace GameModeTurbo.Tests;

public class ProtectedGuardrailsTests
{
    [Theory]
    [InlineData("vgc")]
    [InlineData("vgk.exe")]
    [InlineData("vgtray")]
    [InlineData("EasyAntiCheat")]
    [InlineData("BEService")]
    [InlineData("VALORANT-Win64-Shipping.exe")]
    [InlineData("cs2.exe")]
    public void AntiCheatAndGameProcesses_AreAlwaysProtected(string processName)
    {
        Assert.True(ProtectedGuardrails.IsProcessProtected(processName));
        Assert.True(ProtectedGuardrails.IsProcessProtectedForProfile(processName, GameProfileType.Valorant));
        Assert.True(ProtectedGuardrails.IsProcessProtectedForProfile(processName, GameProfileType.CounterStrike2));
        Assert.True(ProtectedGuardrails.IsProcessProtectedForProfile(processName, GameProfileType.Custom));
    }

    [Theory]
    [InlineData("csrss")]
    [InlineData("lsass.exe")]
    [InlineData("dwm")]
    [InlineData("explorer")]
    [InlineData("MsMpEng")]
    [InlineData("GameModeTurbo")]
    [InlineData("GameModeTurbo.exe")]
    [InlineData("GameModeTurbo.UI")]
    public void CriticalWindowsAndSelfProcesses_AreAlwaysProtected(string processName)
    {
        Assert.True(ProtectedGuardrails.IsProcessProtected(processName));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void BlankOrNullProcessNames_FailClosedAsProtected(string? processName)
    {
        Assert.True(ProtectedGuardrails.IsProcessProtected(processName));
        Assert.True(ProtectedGuardrails.IsProcessProtectedForProfile(processName, GameProfileType.Custom));
    }

    [Theory]
    [InlineData("chrome.exe")]
    [InlineData("spotify")]
    [InlineData("OneDrive")]
    public void NormalUserApps_AreNotProtectedByDefault(string processName)
    {
        Assert.False(ProtectedGuardrails.IsProcessProtected(processName));
        Assert.False(ProtectedGuardrails.IsProcessProtectedForProfile(processName, GameProfileType.Valorant));
        Assert.False(ProtectedGuardrails.IsProcessProtectedForProfile(processName, GameProfileType.CounterStrike2));
    }

    [Fact]
    public void ProfileSpecificLaunchers_AreProtectedOnlyForTheirActiveProfile()
    {
        Assert.True(ProtectedGuardrails.IsProcessProtectedForProfile("steam.exe", GameProfileType.CounterStrike2));
        Assert.False(ProtectedGuardrails.IsProcessProtectedForProfile("steam.exe", GameProfileType.Valorant));

        Assert.True(ProtectedGuardrails.IsProcessProtectedForProfile("RiotClientServices.exe", GameProfileType.Valorant));
        Assert.False(ProtectedGuardrails.IsProcessProtectedForProfile("RiotClientServices.exe", GameProfileType.CounterStrike2));
    }

    [Theory]
    [InlineData("WSearch")]
    [InlineData("wsearch")]
    [InlineData("wuauserv")]
    [InlineData("Spooler")]
    [InlineData("DiagTrack")]
    [InlineData("SysMain")]
    [InlineData("sysmain")]
    public void AllowlistedServices_AreAllowedToStop(string serviceName)
    {
        Assert.True(ProtectedGuardrails.IsServiceAllowedToStop(serviceName));
    }

    [Theory]
    [InlineData("vgc")]
    [InlineData("vgk")]
    [InlineData("WinDefend")]
    [InlineData("Audiosrv")]
    [InlineData("Dhcp")]
    [InlineData("SomeRandomService")]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void ProtectedOrUnlistedServices_AreRejected(string? serviceName)
    {
        Assert.False(ProtectedGuardrails.IsServiceAllowedToStop(serviceName));
    }
}
