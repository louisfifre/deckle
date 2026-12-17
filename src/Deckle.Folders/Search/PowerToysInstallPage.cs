using Deckle.Diagnostics;
using Windows.System;

namespace Deckle.Folders;

public static class PowerToysInstallPage
{
    public static readonly Uri StoreUri = new("ms-windows-store://pdp/?ProductId=XP89DCGQ3K6VLD");

    public static readonly Uri WebUri = new("https://learn.microsoft.com/windows/powertoys/install");

    public static async Task OpenAsync()
    {
        string page = "store";
        try
        {
            LaunchQuerySupportStatus store = await Launcher.QueryUriSupportAsync(StoreUri, LaunchQuerySupportType.Uri);
            Uri uri = StoreUri;
            if (store != LaunchQuerySupportStatus.Available)
            {
                page = "web";
                uri = WebUri;
            }
            if (await Launcher.LaunchUriAsync(uri)) DeckleFoldersSource.Log.PowerToysPageOpened(page);
            else DeckleFoldersSource.Log.PowerToysPageNotOpened(page, "LaunchRefused");
        }
        catch (Exception ex)
        {
            DeckleFoldersSource.Log.PowerToysPageNotOpened(page, ExceptionTypeName.Of(ex));
        }
    }
}
