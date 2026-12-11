using System.Runtime.InteropServices;
using Deckle.Orchestration;
using Xunit;
using static Deckle.Orchestration.DisplayConfigNativeMethods;

namespace Deckle.Orchestration.Tests;

// CCD calls trust the size in each packet header; a wrong layout makes Windows reject the packet or read past it.
[Trait("Category", "unit")]
public sealed class DisplayConfigLayoutTests
{
    [Fact]
    public void PathInfoMatchesTheHeader()
    {
        Assert.Equal(20, Marshal.SizeOf<DISPLAYCONFIG_PATH_SOURCE_INFO>());
        Assert.Equal(48, Marshal.SizeOf<DISPLAYCONFIG_PATH_TARGET_INFO>());
        Assert.Equal(72, Marshal.SizeOf<DISPLAYCONFIG_PATH_INFO>());
    }

    [Fact]
    public void ModeInfoMatchesTheHeader()
    {
        Assert.Equal(64, Marshal.SizeOf<DISPLAYCONFIG_MODE_INFO>());
    }

    [Fact]
    public void DeviceInfoPacketsMatchTheHeader()
    {
        Assert.Equal(20, Marshal.SizeOf<DISPLAYCONFIG_DEVICE_INFO_HEADER>());
        Assert.Equal(84, Marshal.SizeOf<DISPLAYCONFIG_SOURCE_DEVICE_NAME>());
        Assert.Equal(420, Marshal.SizeOf<DISPLAYCONFIG_TARGET_DEVICE_NAME>());
    }

    [Fact]
    public void AdvancedColorPacketsMatchTheHeader()
    {
        Assert.Equal(32, Marshal.SizeOf<DISPLAYCONFIG_GET_ADVANCED_COLOR_INFO>());
        Assert.Equal(24, Marshal.SizeOf<DISPLAYCONFIG_SET_ADVANCED_COLOR_STATE>());
        Assert.Equal(36, Marshal.SizeOf<DISPLAYCONFIG_GET_ADVANCED_COLOR_INFO_2>());
        Assert.Equal(24, Marshal.SizeOf<DISPLAYCONFIG_SET_HDR_STATE>());
    }

    [Fact]
    public void HeaderCarriesThePacketSize()
    {
        DISPLAYCONFIG_DEVICE_INFO_HEADER header = Header<DISPLAYCONFIG_SET_HDR_STATE>(
            DISPLAYCONFIG_DEVICE_INFO_SET_HDR_STATE, default, 7);

        Assert.Equal(16u, header.type);
        Assert.Equal((uint)Marshal.SizeOf<DISPLAYCONFIG_SET_HDR_STATE>(), header.size);
        Assert.Equal(7u, header.id);
    }
}
