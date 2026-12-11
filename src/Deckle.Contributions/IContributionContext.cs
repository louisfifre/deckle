namespace Deckle.Contributions;

public interface IContributionContext
{
    string ModuleDirectory(string moduleId);

    bool IsModulePresent(string moduleId);

    bool DeveloperModeEnabled { get; }

    void OpenSettingsPage(string pageTag);
}
