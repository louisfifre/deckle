using Deckle.Diagnostics;
using Deckle.Inference.Onnx;
using Deckle.Transcription.Parakeet.Tokenization;

namespace Deckle.Transcription.Parakeet;

internal sealed class OnnxParakeetModelLoader : IParakeetModelLoader
{
    public ParakeetLoadOutcome Load(ParakeetModelFiles files, ParakeetEncoderPrecision precision, bool useGpu)
    {
        string encoderPath = precision == ParakeetEncoderPrecision.Fp16 ? files.EncoderFp16 : files.EncoderFp32;
        foreach (string required in new[] { files.Vocabulary, ParakeetModelFiles.BundledPreprocessor, encoderPath, files.DecoderJoint })
        {
            if (!File.Exists(required)) return ParakeetLoadOutcome.Failed("file_not_found", required);
        }

        var opened = new List<IDisposable>();
        try
        {
            ParakeetVocabulary vocabulary = ParakeetVocabulary.Load(files.Vocabulary);

            var preprocessor = Track(opened, new OnnxModelSession(ParakeetModelFiles.BundledPreprocessor));
            (OnnxModelSession encoderSession, string accelerator, string? fallbackType) = OpenEncoder(encoderPath, useGpu);
            opened.Add(encoderSession);
            var decoderJoint = Track(opened, new OnnxModelSession(files.DecoderJoint));

            OnnxTdtJoint.Validate(decoderJoint, vocabulary.Count);
            var joint = new OnnxTdtJoint(decoderJoint, vocabulary.Count);
            var encoder = new OnnxParakeetEncoder(preprocessor, encoderSession);

            return ParakeetLoadOutcome.Loaded(new ParakeetLoadedModel(
                vocabulary, encoder, joint, accelerator, fallbackType, [.. opened]));
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            foreach (IDisposable session in opened) session.Dispose();
            return ParakeetLoadOutcome.Failed("init_failed", files.Directory, ExceptionTypeName.Of(ex), ex.Message);
        }
    }

    private static (OnnxModelSession Session, string Accelerator, string? FallbackType) OpenEncoder(string path, bool useGpu)
    {
        if (useGpu)
        {
            try
            {
                return (new OnnxModelSession(path, OnnxSessionOptions.DirectMl()), ParakeetAccelerators.DirectMl, null);
            }
            catch (OnnxDeviceUnavailableException ex)
            {
                int threads = Math.Max(1, Environment.ProcessorCount / 2);
                return (new OnnxModelSession(path, OnnxSessionOptions.Cpu(threads)), ParakeetAccelerators.Cpu, ExceptionTypeName.Of(ex));
            }
        }

        int cpuThreads = Math.Max(1, Environment.ProcessorCount / 2);
        return (new OnnxModelSession(path, OnnxSessionOptions.Cpu(cpuThreads)), ParakeetAccelerators.Cpu, null);
    }

    private static T Track<T>(List<IDisposable> opened, T session) where T : IDisposable
    {
        opened.Add(session);
        return session;
    }
}
