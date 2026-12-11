using Windows.ApplicationModel.DataTransfer;

namespace Deckle.Projects.Views;

internal static class ProjectDragData
{
    public const string Format = "Deckle.Projects.ProjectId";

    public static void Put(DataPackage data, string projectId)
    {
        data.SetData(Format, projectId);
        data.Properties[Format] = projectId;
        data.RequestedOperation = DataPackageOperation.Move;
    }

    public static bool IsProject(DataPackageView data) => data.Contains(Format);

    public static string? PeekId(DataPackageView data) =>
        data.Properties.TryGetValue(Format, out object? id) ? id as string : null;

    public static async Task<string?> TakeAsync(DataPackageView data)
    {
        if (!data.Contains(Format)) return null;
        return await data.GetDataAsync(Format) as string;
    }
}
