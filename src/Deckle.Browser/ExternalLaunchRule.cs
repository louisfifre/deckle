namespace Deckle.Browser;

public enum ExternalLaunchAnswer { Cancel, Launch, Ask }

public static class ExternalLaunchRule
{
    public static ExternalLaunchAnswer Decide(bool isUserInitiated, bool alwaysAllowed) =>
        !isUserInitiated ? ExternalLaunchAnswer.Cancel
        : alwaysAllowed ? ExternalLaunchAnswer.Launch
        : ExternalLaunchAnswer.Ask;
}
