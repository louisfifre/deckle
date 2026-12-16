using Deckle.Inference.Onnx;

namespace Deckle.Transcription.Parakeet;

internal sealed class OnnxParakeetEncoder : IParakeetEncoder
{
    private static readonly string[] PreprocessorOutputs = ["features", "features_lens"];
    private static readonly string[] EncoderOutputs = ["outputs", "encoded_lengths"];

    private readonly OnnxModelSession _preprocessor;
    private readonly OnnxModelSession _encoder;

    public OnnxParakeetEncoder(OnnxModelSession preprocessor, OnnxModelSession encoder)
    {
        _preprocessor = preprocessor;
        _encoder = encoder;
    }

    public IReadOnlyList<ReadOnlyMemory<float>> Encode(ReadOnlySpan<float> samples)
    {
        int sampleCount = samples.Length;
        IReadOnlyList<OnnxTensorOutput> mel = _preprocessor.RunNamed(
        [
            OnnxTensorInput.Float("waveforms", samples.ToArray(), [1, sampleCount]),
            OnnxTensorInput.Int64("waveforms_lens", [sampleCount], [1]),
        ], PreprocessorOutputs);
        OnnxTensorOutput features = mel[0];
        OnnxTensorOutput featureLengths = mel[1];

        IReadOnlyList<OnnxTensorOutput> encoded = _encoder.RunNamed(
        [
            OnnxTensorInput.Float("audio_signal", features.Floats!, features.Shape),
            OnnxTensorInput.Int64("length", featureLengths.Longs!, [1]),
        ], EncoderOutputs);
        OnnxTensorOutput outputs = encoded[0];
        long encodedLength = encoded[1].Longs![0];

        int width = outputs.Shape[1];
        int steps = outputs.Shape[2];
        int usable = (int)Math.Min(encodedLength, steps);
        float[] data = outputs.Floats!;

        var frames = new ReadOnlyMemory<float>[usable];
        for (int t = 0; t < usable; t++)
        {
            var frame = new float[width];
            for (int d = 0; d < width; d++) frame[d] = data[d * steps + t];
            frames[t] = frame;
        }
        return frames;
    }
}
