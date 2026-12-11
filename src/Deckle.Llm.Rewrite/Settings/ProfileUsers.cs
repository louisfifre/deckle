using Deckle.Core;
using Deckle.Llm;

namespace Deckle.Llm.Rewrite;

public enum ProfileUserKind
{
    Dictation,

    Shortcut,
}

public sealed record ProfileUser(ProfileUserKind Kind, HotkeyChord? Chord = null);

public static class ProfileUsers
{
    public static IReadOnlyList<ProfileUser> Of(RewriteProfile profile, LlmSettings settings)
    {
        var users = new List<ProfileUser>();

        DictationRewriteSettings dictation = settings.Dictation;
        if (dictation.Enabled && dictation.Steps.Exists(step => step.ProfileId == profile.Id))
            users.Add(new ProfileUser(ProfileUserKind.Dictation));

        if (profile.HasActiveHotkey)
            users.Add(new ProfileUser(ProfileUserKind.Shortcut, profile.Hotkey));

        return users;
    }

    public static bool ParagraphCorrectionUses(
        LlmProvider provider, IReadOnlyList<LlmProvider> providers, bool paragraphCorrectionOn) =>
        paragraphCorrectionOn
        && ReferenceEquals(OllamaParagraphRewriteProbe.FindProvider(providers), provider);
}
