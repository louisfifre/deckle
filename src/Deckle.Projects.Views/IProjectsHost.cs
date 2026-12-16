using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;

namespace Deckle.Projects.Views;

internal interface IProjectsHost
{
    DispatcherQueue Dispatcher { get; }

    XamlRoot? XamlRoot { get; }

    void NavigateTo(ProjectsTarget target);

    void GoBack();

    Task<string?> PickFolderAsync();
}
