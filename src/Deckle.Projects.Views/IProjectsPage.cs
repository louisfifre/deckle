namespace Deckle.Projects.Views;

internal enum RefreshReason
{
    Requested,

    WindowActivated,
}

internal interface IProjectsPage : IDisposable
{
    Task RefreshAsync(RefreshReason reason);
}
