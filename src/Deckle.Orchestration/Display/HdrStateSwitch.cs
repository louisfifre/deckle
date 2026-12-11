using static Deckle.Orchestration.DisplayConfigNativeMethods;

namespace Deckle.Orchestration;

internal static class HdrStateSwitch
{
    private static bool UseHdrPair => OperatingSystem.IsWindowsVersionAtLeast(10, 0, 26100);

    public static string ApiName => UseHdrPair ? "hdr_state" : "advanced_color";

    public static bool TryRead(LUID adapter, uint target, out bool supported, out bool enabled)
    {
        if (UseHdrPair)
        {
            var info = new DISPLAYCONFIG_GET_ADVANCED_COLOR_INFO_2
            {
                header = Header<DISPLAYCONFIG_GET_ADVANCED_COLOR_INFO_2>(
                    DISPLAYCONFIG_DEVICE_INFO_GET_ADVANCED_COLOR_INFO_2, adapter, target),
            };
            if (DisplayConfigGetDeviceInfo(ref info) == ERROR_SUCCESS)
            {
                supported = (info.value & HighDynamicRangeSupportedBit) != 0;
                enabled = (info.value & HighDynamicRangeUserEnabledBit) != 0;
                return true;
            }
        }
        else
        {
            var info = new DISPLAYCONFIG_GET_ADVANCED_COLOR_INFO
            {
                header = Header<DISPLAYCONFIG_GET_ADVANCED_COLOR_INFO>(
                    DISPLAYCONFIG_DEVICE_INFO_GET_ADVANCED_COLOR_INFO, adapter, target),
            };
            if (DisplayConfigGetDeviceInfo(ref info) == ERROR_SUCCESS)
            {
                supported = (info.value & AdvancedColorSupportedBit) != 0;
                enabled = (info.value & AdvancedColorEnabledBit) != 0;
                return true;
            }
        }

        supported = false;
        enabled = false;
        return false;
    }

    public static bool TrySet(LUID adapter, uint target, bool enable, out int error)
    {
        if (UseHdrPair)
        {
            var packet = new DISPLAYCONFIG_SET_HDR_STATE
            {
                header = Header<DISPLAYCONFIG_SET_HDR_STATE>(DISPLAYCONFIG_DEVICE_INFO_SET_HDR_STATE, adapter, target),
                value = enable ? 1u : 0u,
            };
            error = DisplayConfigSetDeviceInfo(ref packet);
        }
        else
        {
            var packet = new DISPLAYCONFIG_SET_ADVANCED_COLOR_STATE
            {
                header = Header<DISPLAYCONFIG_SET_ADVANCED_COLOR_STATE>(
                    DISPLAYCONFIG_DEVICE_INFO_SET_ADVANCED_COLOR_STATE, adapter, target),
                value = enable ? 1u : 0u,
            };
            error = DisplayConfigSetDeviceInfo(ref packet);
        }
        return error == ERROR_SUCCESS;
    }
}
