namespace Deckle.Autocorrect;

public static class ParagraphCorrectionGate
{
    public static bool IsActive(AutocorrectSettings settings, FocusedSurface? surface, bool ollamaAvailable)
    {
        if (!settings.ParagraphCorrection || !settings.Enabled || !ollamaAvailable)
            return false;

        if (surface is null) return true;

        return surface.IsTextEditable
            && !surface.IsPassword
            && settings.IsEnabledFor(surface.ProcessName);
    }
}
