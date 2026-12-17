using System.Diagnostics;
using Deckle.Diagnostics;

namespace Deckle.Vision;

public sealed partial class FrameSampler
{
    public bool Process(CapturedFrame frame)
    {
        if (_disposed) return false;
        if (frame.TexturePtr == 0) return false;

        nint capturedTex = frame.TexturePtr;

        try
        {
            lock (_lock)
            {
                if (_disposed) return false;

                if (_path == FrameSamplerPath.GpuReduction)
                {
                    switch (ProcessReduced(frame, capturedTex))
                    {
                        case ReduceOutcome.Sampled: return true;
                        case ReduceOutcome.Failed: return false;
                    }

                    _path = FrameSamplerPath.Legacy;
                    ReleaseReductionResources();
                    CreateLegacyResources();
                }

                unsafe
                {
                    var ctxVtbl = *(nint**)_d3dContext;

                    var copySubresourceRegion = (delegate* unmanaged<nint, nint, uint, uint, uint, uint, nint, uint, void*, void>)
                        ctxVtbl[ScreenCaptureInterop.D3D11Vtbl.Context_CopySubresourceRegion];
                    copySubresourceRegion(_d3dContext, _intermediateTex, 0, 0, 0, 0, capturedTex, 0, null);

                    var generateMips = (delegate* unmanaged<nint, nint, void>)
                        ctxVtbl[ScreenCaptureInterop.D3D11Vtbl.Context_GenerateMips];
                    generateMips(_d3dContext, _intermediateSrv);

                    copySubresourceRegion(_d3dContext, _stagingTex, 0, 0, 0, 0, _intermediateTex, (uint)_targetMip, null);

                    var map = (delegate* unmanaged<nint, nint, uint, uint, uint, ScreenCaptureInterop.D3D11_MAPPED_SUBRESOURCE*, int>)
                        ctxVtbl[ScreenCaptureInterop.D3D11Vtbl.Context_Map];
                    ScreenCaptureInterop.D3D11_MAPPED_SUBRESOURCE mapped;
                    int hr = map(_d3dContext, _stagingTex, 0, ScreenCaptureInterop.D3D11_MAP_READ, 0, &mapped);
                    if (hr != 0)
                    {
                        Volatile.Write(ref _lastFailure, new FrameFailure("sampler_map", hr, "", ""));
                        DeckleVisionSource.Log.SamplerMapFailedDetail(hr);
                        return false;
                    }

                    try
                    {
                        PublishMapped(frame.TimestampTicks, in mapped);
                    }
                    finally
                    {
                        var unmap = (delegate* unmanaged<nint, nint, uint, void>)
                            ctxVtbl[ScreenCaptureInterop.D3D11Vtbl.Context_Unmap];
                        unmap(_d3dContext, _stagingTex, 0);
                    }
                }
            }

            return true;
        }
        catch (Exception ex)
        {
            Volatile.Write(ref _lastFailure, new FrameFailure(
                "sampler_process", ex.HResult, ExceptionTypeName.Of(ex), ex.Message));
            DeckleVisionSource.Log.SamplerProcessFailedDetail(
                ExceptionTypeName.Of(ex), ex.Message);
            return false;
        }
    }

}
