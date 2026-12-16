namespace Deckle.Transcription.Parakeet.Decoding;

internal sealed record TdtDecoderState(float[] Hidden, float[] Cell);

internal sealed record TdtJointOutput(float[] TokenLogits, float[] DurationLogits, TdtDecoderState State);

internal interface ITdtJoint
{
    TdtDecoderState CreateInitialState();

    TdtJointOutput Step(ReadOnlyMemory<float> encoderFrame, int lastToken, TdtDecoderState state);
}
