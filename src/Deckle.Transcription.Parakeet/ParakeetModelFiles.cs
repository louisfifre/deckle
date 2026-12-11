namespace Deckle.Transcription.Parakeet;

public sealed record ParakeetModelFiles(string Directory)
{
    public const string DefaultFolderName = EngineSettings.DefaultParakeetFolderName;

    public static ParakeetModelFiles Resolve(string configuredDirectory, string modelsDirectory) =>
        new(string.IsNullOrWhiteSpace(configuredDirectory)
            ? Path.Combine(modelsDirectory, DefaultFolderName)
            : configuredDirectory);

    public static string BundledPreprocessor { get; } =
        Path.Combine(AppContext.BaseDirectory, "parakeet-nemo128.onnx");

    public string EncoderFp32 => Path.Combine(Directory, "fp32", "encoder-model.onnx");

    public string EncoderFp16 => Path.Combine(Directory, "fp16", "encoder-model.fp16.onnx");

    public string DecoderJoint => Path.Combine(Directory, "fp32", "decoder_joint-model.onnx");

    public string EncoderFp32Data000 => Path.Combine(Directory, "fp32", "encoder-model.onnx.data.000");

    public string EncoderFp32Data001 => Path.Combine(Directory, "fp32", "encoder-model.onnx.data.001");

    public string DecoderJointData => Path.Combine(Directory, "fp32", "decoder_joint-model.onnx.data");

    public string Vocabulary => Path.Combine(Directory, "vocab.txt");

    public string EncoderFor(ParakeetEncoderPrecision precision) =>
        precision == ParakeetEncoderPrecision.Fp16 ? EncoderFp16 : EncoderFp32;

    public IReadOnlyList<string> RequiredFor(ParakeetEncoderPrecision precision) =>
        [Vocabulary, EncoderFor(precision), DecoderJoint];

    public bool IsCompleteFor(ParakeetEncoderPrecision precision) => RequiredFor(precision).All(File.Exists);
    public bool HasFp16Encoder => File.Exists(EncoderFp16);
}
