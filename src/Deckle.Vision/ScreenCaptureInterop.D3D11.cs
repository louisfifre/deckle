using System.Runtime.InteropServices;

namespace Deckle.Vision;

internal static partial class ScreenCaptureInterop
{
    // D3D11 vtable indices follow d3d11.h declaration order from IUnknown::QueryInterface = 0; a published COM interface never changes.

    internal static class D3D11Vtbl
    {
        public const int Device_CreateBuffer               = 3;
        public const int Device_CreateTexture2D            = 5;
        public const int Device_CreateShaderResourceView   = 7;
        public const int Device_CreateUnorderedAccessView  = 8;
        public const int Device_CreateComputeShader        = 18;
        public const int Device_GetImmediateContext        = 40;

        public const int Context_Map                       = 14;
        public const int Context_Unmap                     = 15;
        public const int Context_Dispatch                  = 41;
        public const int Context_CopySubresourceRegion     = 46;
        public const int Context_CopyResource              = 47;
        public const int Context_GenerateMips              = 54;
        public const int Context_CSSetShaderResources      = 67;
        public const int Context_CSSetUnorderedAccessViews = 68;
        public const int Context_CSSetShader               = 69;
        public const int Context_CSSetConstantBuffers      = 71;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct D3D11_BUFFER_DESC
    {
        public uint ByteWidth;
        public uint Usage;
        public uint BindFlags;
        public uint CPUAccessFlags;
        public uint MiscFlags;
        public uint StructureByteStride;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct D3D11_SUBRESOURCE_DATA
    {
        public nint pSysMem;
        public uint SysMemPitch;
        public uint SysMemSlicePitch;
    }

    // D3D11_UNORDERED_ACCESS_VIEW_DESC is 20 bytes whatever the dimension: the union is sized for Texture3D (three uints).
    [StructLayout(LayoutKind.Sequential)]
    public struct D3D11_UAV_BUFFER_DESC
    {
        public uint Format;
        public uint ViewDimension;
        public uint FirstElement;
        public uint NumElements;
        public uint Flags;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct D3D11_TEXTURE2D_DESC
    {
        public uint Width;
        public uint Height;
        public uint MipLevels;
        public uint ArraySize;
        public uint Format;
        public uint SampleDescCount;
        public uint SampleDescQuality;
        public uint Usage;
        public uint BindFlags;
        public uint CPUAccessFlags;
        public uint MiscFlags;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct D3D11_BOX
    {
        public uint Left;
        public uint Top;
        public uint Front;
        public uint Right;
        public uint Bottom;
        public uint Back;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct D3D11_MAPPED_SUBRESOURCE
    {
        public nint pData;
        public uint RowPitch;
        public uint DepthPitch;
    }

    public const uint D3D11_USAGE_DEFAULT         = 0;
    public const uint D3D11_USAGE_IMMUTABLE       = 1;
    public const uint D3D11_USAGE_STAGING         = 3;

    public const uint D3D11_BIND_SHADER_RESOURCE  = 0x8;
    public const uint D3D11_BIND_CONSTANT_BUFFER  = 0x4;
    public const uint D3D11_BIND_RENDER_TARGET    = 0x20;
    public const uint D3D11_BIND_UNORDERED_ACCESS = 0x80;

    public const uint D3D11_UAV_DIMENSION_BUFFER  = 1;
    public const uint D3D11_BUFFER_UAV_FLAG_RAW   = 0x1;

    public const uint D3D11_RESOURCE_MISC_BUFFER_ALLOW_RAW_VIEWS = 0x20;

    public const uint D3D11_CPU_ACCESS_WRITE      = 0x10000;
    public const uint D3D11_CPU_ACCESS_READ       = 0x20000;

    public const uint D3D11_RESOURCE_MISC_GENERATE_MIPS = 0x1;

    public const uint D3D11_MAP_READ              = 1;

    // With the DO_NOT_WAIT map flag, Map returns DXGI_ERROR_WAS_STILL_DRAWING at once instead of waiting for the GPU.
    public const uint D3D11_MAP_FLAG_DO_NOT_WAIT  = 0x100000;
    public const int  DXGI_ERROR_WAS_STILL_DRAWING = unchecked((int)0x887A000A);

    public const uint DXGI_FORMAT_R32_TYPELESS         = 39;
    public const uint DXGI_FORMAT_B8G8R8A8_UNORM       = 87;
    public const uint DXGI_FORMAT_R16G16B16A16_FLOAT   = 10;
}
