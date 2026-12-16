namespace Deckle.Llm.Rewrite;

public static class LlmResetDefaults
{
    public static LlmSettings From(LlmSettings current)
    {
        var fresh = new LlmSettings { Profiles = [.. current.Profiles] };
        LlmSettingsNormalizer.Apply(fresh);
        fresh.Dictation.Enabled = current.Dictation?.Enabled ?? false;
        return fresh;
    }
}
