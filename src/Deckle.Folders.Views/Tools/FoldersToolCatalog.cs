using Deckle.Core;

namespace Deckle.Folders.Views;

public static class FoldersToolCatalog
{
    private const string ModuleId = "folders";

    private static readonly object DescriptionsLock = new();
    private static PhotoDescriptions? _descriptions;
    private static ItemPropertyStore? _properties;
    private static ViewProperties? _viewProperties;

    internal static FileMarkQueue MarkQueue { get; } = new();

    internal static ItemPropertyStore ItemProperties
    {
        get
        {
            lock (DescriptionsLock)
            {
                return _properties ??= new ItemPropertyStore(
                    AppPaths.GetModuleDirectory(ModuleId), MarkStoreOf, DescriptionsOf);
            }
        }
    }

    internal static ItemLabels Labels =>
        new([.. ItemProperties.LabelsProperties().Select(p => p.Id)], ItemProperties.LabelsOf);

    internal static ViewProperties ViewProperties
    {
        get
        {
            lock (DescriptionsLock)
            {
                return _viewProperties ??= new ViewProperties(AppPaths.GetModuleDirectory(ModuleId));
            }
        }
    }

    private static readonly Dictionary<string, FileMarkStore> MarkStores = new(FolderPaths.Comparer);

    internal static FileMarkStore MarkStoreOf(string folder)
    {
        string key = FolderPaths.Normalize(folder);
        lock (MarkStores)
        {
            if (!MarkStores.TryGetValue(key, out FileMarkStore? store))
            {
                MarkStores[key] = store = new FileMarkStore(AppPaths.GetModuleDirectory(ModuleId), key);
            }
            return store;
        }
    }

    private static readonly Dictionary<string, ItemDescriptionStore> OwnDescriptions = new(FolderPaths.Comparer);

    internal static ItemDescriptionStore DescriptionsOf(string folder)
    {
        if (_descriptions is { } shared) return shared.StoreOf(folder);
        lock (OwnDescriptions)
        {
            if (!OwnDescriptions.TryGetValue(folder, out ItemDescriptionStore? store))
            {
                OwnDescriptions[folder] = store = new ItemDescriptionStore(AppPaths.GetModuleDirectory(ModuleId), folder);
            }
            return store;
        }
    }

    public static IPhotoDescriptionModel? PhotoDescriptionModel { get; set; }

    public static Func<PhotoDescriptionFailure?>? PhotoDescriptionReadiness { get; set; }

    public static Action? OpenPhotoDescriptionSettings { get; set; }

    public static int PhotoDescriptionRunsGoingOn => _descriptions?.RunsGoingOn ?? 0;

    internal static IReadOnlyList<IFoldersTool> Create()
    {
        string moduleDirectory = AppPaths.GetModuleDirectory(ModuleId);
        FileMarkQueue marks = MarkQueue;
        PhotoDescriptions? descriptions = Descriptions(moduleDirectory);
        return
        [
            new FilesTool(moduleDirectory, marks, descriptions),
            new PhotosTool(moduleDirectory, marks, descriptions),
            new SizesTool(moduleDirectory, marks, descriptions),
            new MapTool(moduleDirectory, marks),
        ];
    }

    private static PhotoDescriptions? Descriptions(string moduleDirectory)
    {
        if (PhotoDescriptionModel is not { } model) return null;
        lock (DescriptionsLock)
        {
            Func<PhotoDescriptionFailure?> readiness = () => PhotoDescriptionReadiness?.Invoke();
            return _descriptions ??= new PhotoDescriptions(
                new PhotoDescriptionQueue(new PhotoDescriber(model)), moduleDirectory, readiness,
                () => OpenPhotoDescriptionSettings);
        }
    }
}
