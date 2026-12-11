using System.Runtime.InteropServices;

namespace Deckle.Core;

public static partial class UIAutomation
{
    private const int UIA_ControlTypePropertyId = 30003;
    private const int UIA_BoundingRectanglePropertyId = 30001;
    private const int UIA_ProcessIdPropertyId   = 30002;
    private const int UIA_IsPasswordPropertyId  = 30019;

    private const int UIA_EditControlTypeId     = 50004;
    private const int UIA_DocumentControlTypeId = 50030;

    // UIA ValueIsReadOnly is TRUE when the Value pattern is absent; Chromium contenteditable reports a non-Edit ControlType
    private const int UIA_IsTextPatternAvailablePropertyId     = 30040;
    private const int UIA_IsValuePatternAvailablePropertyId    = 30043;
    private const int UIA_ValueIsReadOnlyPropertyId            = 30046;
    private const int UIA_IsTextEditPatternAvailablePropertyId = 30149;

    private static readonly Guid CLSID_CUIAutomation =
        new("FF48DBA4-60EF-4201-AA87-54103EEF594E");

    private static IUIAutomation? _instance;
    private static readonly object _lock = new();

    public static bool TryDescribeFocusedElement(
        out bool isPassword, out bool isTextEditable, out int processId, out string diagnostic)
    {
        isPassword = false;
        isTextEditable = false;
        processId = 0;
        try
        {
            var ua = GetInstance();
            int hr = ua.GetFocusedElement(out var el);
            if (hr != 0 || el is null)
            {
                diagnostic = $"GetFocusedElement hr=0x{hr:X} el={(el is null ? "null" : "ok")}";
                return false;
            }

            int passwordHr = el.GetCurrentPropertyValue(UIA_IsPasswordPropertyId, out var pw);
            if (passwordHr != 0 || pw is not bool password)
            {
                diagnostic = $"IsPassword unavailable hr=0x{passwordHr:X} type={pw?.GetType().Name ?? "null"}";
                return false;
            }
            isPassword = password;

            int controlType = 0;
            if (el.GetCurrentPropertyValue(UIA_ControlTypePropertyId, out var ct) == 0 && ct is not null)
                controlType = Convert.ToInt32(ct);

            bool hasTextPattern     = GetBool(el, UIA_IsTextPatternAvailablePropertyId);
            bool hasValuePattern    = GetBool(el, UIA_IsValuePatternAvailablePropertyId);
            bool hasTextEditPattern = GetBool(el, UIA_IsTextEditPatternAvailablePropertyId);
            bool valueReadOnly      = !hasValuePattern || GetBool(el, UIA_ValueIsReadOnlyPropertyId);

            isTextEditable = controlType == UIA_EditControlTypeId
                          || controlType == UIA_DocumentControlTypeId
                          || hasTextEditPattern
                          || (hasValuePattern && !valueReadOnly)
                          || hasTextPattern;

            if (el.GetCurrentPropertyValue(UIA_ProcessIdPropertyId, out var pid) == 0 && pid is not null)
                processId = Convert.ToInt32(pid);

            diagnostic =
                $"ctrl={controlType} text={hasTextPattern} value={hasValuePattern} "
                + $"value_ro={valueReadOnly} textedit={hasTextEditPattern}";
            return true;
        }
        catch (Exception ex)
        {
            diagnostic = $"UIA exception: {ex.GetType().Name}: {ex.Message}";
            return false;
        }
    }

    public static bool TryGetFocusedElementBounds(out ScreenRect bounds)
    {
        bounds = default;
        try
        {
            var ua = GetInstance();
            if (ua.GetFocusedElement(out var el) != 0 || el is null) return false;
            if (el.GetCurrentPropertyValue(UIA_BoundingRectanglePropertyId, out var value) != 0)
                return false;
            if (value is not double[] rect || rect.Length != 4) return false;
            if (rect[2] <= 0 || rect[3] <= 0) return false;

            bounds = new ScreenRect(
                (int)Math.Round(rect[0]),
                (int)Math.Round(rect[1]),
                (int)Math.Round(rect[2]),
                (int)Math.Round(rect[3]));
            return true;
        }
        catch
        {
            return false;
        }
    }

    // UIA returns a non-bool COM sentinel for an unsupported property; only VT_BOOL TRUE means true
    private static bool GetBool(IUIAutomationElement el, int propertyId)
        => el.GetCurrentPropertyValue(propertyId, out var v) == 0 && v is bool b && b;

    private static IUIAutomation GetInstance()
    {
        if (_instance is not null) return _instance;
        lock (_lock)
        {
            if (_instance is not null) return _instance;
            Type? t = Type.GetTypeFromCLSID(CLSID_CUIAutomation, throwOnError: true);
            _instance = (IUIAutomation)Activator.CreateInstance(t!)!;
            return _instance;
        }
    }

    // Declared up to GetFocusedElement (vtable slot 5); earlier slots are opaque placeholders.
    [ComImport]
    [Guid("30CBE57D-D9D0-452A-AB13-7AC5AC4825EE")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IUIAutomation
    {
        [PreserveSig] int CompareElements(IntPtr el1, IntPtr el2, out int areSame);
        [PreserveSig] int CompareRuntimeIds(IntPtr ra1, IntPtr ra2, out int areSame);
        [PreserveSig] int GetRootElement(out IUIAutomationElement? root);
        [PreserveSig] int ElementFromHandle(IntPtr hwnd, out IUIAutomationElement? el);
        [PreserveSig] int ElementFromPoint(POINT pt, out IUIAutomationElement? el);
        [PreserveSig] int GetFocusedElement(out IUIAutomationElement? el);
    }

    // Declared in vtable order up to GetCurrentPatternAs (slot 11).
    [ComImport]
    [Guid("D22108AA-8AC5-49A5-837B-37BBB3D7591E")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IUIAutomationElement
    {
        [PreserveSig] int SetFocus();
        [PreserveSig] int GetRuntimeId(
            [MarshalAs(UnmanagedType.SafeArray, SafeArraySubType = VarEnum.VT_I4)]
            out int[] runtimeId);
        [PreserveSig] int FindFirst(int scope, IntPtr condition, out IUIAutomationElement? found);
        [PreserveSig] int FindAll(int scope, IntPtr condition, out IntPtr found);
        [PreserveSig] int FindFirstBuildCache(int scope, IntPtr condition, IntPtr cacheRequest, out IUIAutomationElement? found);
        [PreserveSig] int FindAllBuildCache(int scope, IntPtr condition, IntPtr cacheRequest, out IntPtr found);
        [PreserveSig] int BuildUpdatedCache(IntPtr cacheRequest, out IUIAutomationElement? updated);
        [PreserveSig] int GetCurrentPropertyValue(int propertyId, [MarshalAs(UnmanagedType.Struct)] out object value);
        [PreserveSig] int GetCurrentPropertyValueEx(
            int propertyId,
            [MarshalAs(UnmanagedType.Bool)] bool ignoreDefaultValue,
            [MarshalAs(UnmanagedType.Struct)] out object value);
        [PreserveSig] int GetCachedPropertyValue(int propertyId, [MarshalAs(UnmanagedType.Struct)] out object value);
        [PreserveSig] int GetCachedPropertyValueEx(
            int propertyId,
            [MarshalAs(UnmanagedType.Bool)] bool ignoreDefaultValue,
            [MarshalAs(UnmanagedType.Struct)] out object value);
        [PreserveSig] int GetCurrentPatternAs(
            int patternId,
            [In] ref Guid riid,
            out IntPtr patternObject);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT { public int X; public int Y; }
}

public readonly record struct ScreenRect(int X, int Y, int Width, int Height)
{
    public int Right => X + Width;
    public int Bottom => Y + Height;
}
