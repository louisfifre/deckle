using Deckle.Diagnostics;

namespace Deckle.Folders;

public enum SearchRoute
{
    InstallPowerToys,
    CommandPalette,
    CouldNotCheck,
}

public static class SearchRouting
{
    public static SearchRoute Choose(ICommandPaletteProbe probe)
    {
        SearchRoute route;
        try
        {
            route = probe.IsInstalled() ? SearchRoute.CommandPalette : SearchRoute.InstallPowerToys;
        }
        catch (Exception ex)
        {
            DeckleFoldersSource.Log.CommandPaletteProbeFailed(ExceptionTypeName.Of(ex));
            route = SearchRoute.CouldNotCheck;
        }
        DeckleFoldersSource.Log.SearchRouted(route switch
        {
            SearchRoute.CommandPalette => "command-palette",
            SearchRoute.CouldNotCheck => "could-not-check",
            _ => "install-powertoys",
        });
        return route;
    }
}
