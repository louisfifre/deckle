using System.Text.Json.Serialization;

namespace Deckle.Transcription;

[JsonConverter(typeof(JsonStringEnumConverter<ParakeetEncoderPrecision>))]
public enum ParakeetEncoderPrecision
{
    Fp32,
    Fp16,
}
