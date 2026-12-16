using System.Diagnostics;
using System.IO;
using Xunit;

namespace Deckle.Inference.Onnx.Tests;

[Trait("Category", "regression")]
public sealed class OnnxModelSessionMemoryTests : IDisposable
{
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

    private static void RunPass(OnnxModelSession session, long length) =>
        session.Run([OnnxTensorInput.Int64("x", [length], [1])], [new float[1]]);

    private static long NativePrivateBytes()
    {
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        using Process self = Process.GetCurrentProcess();
        return self.PrivateMemorySize64 - GC.GetGCMemoryInfo().TotalCommittedBytes;
    }
}
