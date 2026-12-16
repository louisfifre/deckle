namespace Deckle.Llm;

public sealed record GenerationImage(byte[] Bytes, string MediaType)
{
    public string ToBase64() => Convert.ToBase64String(Bytes);
}
