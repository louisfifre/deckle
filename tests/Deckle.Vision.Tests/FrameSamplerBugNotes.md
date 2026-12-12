# Frame sampler bug notes

## Ambient Light crashed the process while the capture ran

- **Trigger:** Ambient Light running with the shader path of the sampler (the read-back ring, since 2026-11-07). The push loop alone was enough: the crash of 2026-11-30 00:56 came before Settings was opened. The Ambient page's preview, redrawn while its settings changed (zones, border mode, cells, depth, brightness curve), added a third thread; whether it made crashes more frequent is not established.
- **Observed symptom:** The process died with 0xC0000005, in `coreclr.dll` at the same offset each time; the Windows Application log (event 1026) gave the managed stacks: `FrameSampler.Process` on the capture thread, `FrameSampler.DrainRing` from `CompletePending` in `AmbientEngine.PushLoopAsync`, and `ScreenCaptureInterop.ReleaseFrame` in the capture loop. Four crashes in four minutes on 2026-11-30, one each on 2026-11-25 and 2026-11-28. Two were preceded by `SamplerPathFallback` with `hr=0x887A0005` (device removed) and no display driver reset in the System log. The crash dumps were taken from outside the process and held no exception context.
- **Cause:** The getter of `LatestSample` called `CompletePending`, which mapped and unmapped the ring's staging buffers on the capture device's immediate context from the push loop and from the UI thread. The sampler's lock serialised those calls with `Process`, but the capture thread also uses that context through `AcquireNextFrame` and `ReleaseFrame`, outside the lock. A D3D11 immediate context takes one thread at a time (Microsoft Learn, "Introduction to Multithreading in Direct3D 11"). That the duplication calls touch the context is inferred from the stacks and the device removal, not read in a Microsoft document. The fix was tried on the maintainer's machine on 2026-11-30 with the gestures that crashed, and held; a bench did not reproduce the crash with the old code.
- **Violated invariant:** Only the capture loop's thread enters the device context; every other reader takes `LatestSample`, a volatile read. Stated in the Threading comment at the top of `FrameSampler.cs`.
- **Recurrence cue:** A call into `_d3dContext` (Map, Copy, Dispatch) reached from a getter, a timer, the push loop or a UI handler; a new consumer of the capture device that keeps its own context work off the capture thread.
- **Regression coverage:** none for the race: it depends on two threads meeting inside the driver and no seam of the design reproduces it on demand. `FrameReductionTests.TheLastFrameBeforeTheScreenGoesStillIsNotStrandedInTheRing` guards what the old getter was for, now done by `CompletePending` on the capture thread's empty wait (`ScreenCaptureService.FrameWaitTimedOut`).

## A lost device sent the sampler to the legacy path

- **Trigger:** The capture device was removed or hung while the shader path ran.
- **Observed symptom:** `SamplerPathFallback` logged `desktop_texture_not_shader_readable` with `hr=0x887A0005`, and the process crashed within the second. The crash is not tied to the fallback by its stack; it is inferred.
- **Cause:** `ProcessReduced` read any refusal of the desktop texture's shader view as a texture no shader can read, and switched to the legacy path, whose textures cannot be created on a lost device.
- **Violated invariant:** The path falls back only for a refusal that belongs to the texture; a lost device fails the frame and lets the capture loop stop on it. Stated at the refusal in `FrameSampler.Reduction.cs`.
- **Recurrence cue:** An HRESULT check that treats every failure as one cause.
- **Regression coverage:** none: WARP cannot lose its device on demand.
