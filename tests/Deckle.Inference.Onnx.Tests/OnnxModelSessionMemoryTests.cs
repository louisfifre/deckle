using System.Diagnostics;
using System.IO;
using Xunit;

namespace Deckle.Inference.Onnx.Tests;

// A session that stays loaded between passes, as the Parakeet encoder does between dictations,
// must not keep the memory of its last pass. With the runtime's CPU memory arena on, every buffer
// a pass allocates stays reserved for the life of the session: the encoder held more than 1 GB of
// activations on top of its weights while Deckle sat idle.
[Trait("Category", "regression")]
public sealed class OnnxModelSessionMemoryTests : IDisposable
{
    // 256 MB of floats: far above the noise of the test process, small enough for any machine.
    private const int Elements = 64 * 1024 * 1024;
    private const long PassBytes = Elements * (long)sizeof(float);

    private readonly string _model = IdentityModelFile.WriteZerosOfLength();

    public void Dispose() => File.Delete(_model);

    [Fact]
    public void CpuSessionGivesBackTheMemoryOfAPassOnceItEnds()
    {
        using var session = new OnnxModelSession(_model, OnnxSessionOptions.Cpu());
        RunPass(session, 1);
        long before = NativePrivateBytes();

        RunPass(session, Elements);

        long retained = NativePrivateBytes() - before;
        Assert.True(retained < PassBytes / 2,
            $"The session kept {retained >> 20} MB after a pass of {PassBytes >> 20} MB.");
    }

    // The output goes to a one-element destination, so the only large buffer is the runtime's own.
    private static void RunPass(OnnxModelSession session, long length) =>
        session.Run([OnnxTensorInput.Int64("x", [length], [1])], [new float[1]]);

    // Private memory outside the managed heap, where the runtime's buffers live.
    private static long NativePrivateBytes()
    {
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        using Process self = Process.GetCurrentProcess();
        return self.PrivateMemorySize64 - GC.GetGCMemoryInfo().TotalCommittedBytes;
    }
}
