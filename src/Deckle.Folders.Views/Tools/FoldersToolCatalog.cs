using Deckle.Core;

namespace Deckle.Folders.Views;

// The tools of the window, in the order of their buttons in the top row
// (boards: Photos, Tailles, Carte; Files, the first, has its button like
// the others, first in the row). One line per tool; the first is the one a folder
// opens in (12.20).
//
// The file tool and the photo tool show and set the same photo marks, so they
// share one queue for the marks' store: a write from one is done before the
// other reads. The store sits in the module's own data folder; the tool seam
// hands no folder to a tool, so the catalog asks AppPaths for the module's,
// by the id the app registers the module under (Deckle.Modules.ModuleIds.Folders,
// which this library does not reference): the same folder, by the same rule.
//
// The model that describes photos comes from the host: this library knows no
// model and no server (IPhotoDescriptionModel's header), so the app sets
// PhotoDescriptionModel before it opens the window, with what tells, without
// asking a server, whether the model can be used (PhotoDescriptionReadiness)
// and the way to its setting (OpenPhotoDescriptionSettings). Null outside the
// app (a test, a window built alone): the tools then have no description to
// offer.
//
// The sizes tool hosts the file tool's list, so it takes the same.
//
// The two tools share the descriptions too (PhotoDescriptions), and those
// belong to the process rather than to a window: one is built on the first
// window and kept, so a folder being described goes on when its window
// closes, and shows its progress again in the next one.
public static class FoldersToolCatalog
{
    private const string ModuleId = "folders";

    private static readonly object DescriptionsLock = new();
    private static PhotoDescriptions? _descriptions;
    private static ItemPropertyStore? _properties;
    private static ViewProperties? _viewProperties;

    // One line of work for the marks' stores of the whole process: the file
    // tool, the photo tool and the Details pane's properties write and read
    // them in turn.
    internal static FileMarkQueue MarkQueue { get; } = new();

    // The properties of files and folders, one store for the process. Its
    // descriptions are the ones the description queue writes into when the app
    // has a model, so a description written shows at once; without a model,
    // the store keeps its own, one per folder. Its marks are the window's
    // (MarkStoreOf), always used through MarkQueue.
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

    // Where the bar's filter and grouping read the labels of an item path.
    internal static ItemLabels Labels =>
        new([.. ItemProperties.LabelsProperties().Select(p => p.Id)], ItemProperties.LabelsOf);

    // The properties the list and the large rows show, one choice for the
    // process: every folder and every window shows the same, and the next
    // start reads it again (ViewProperties).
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

    // The marks' store of a folder: one instance for the process, as the
    // descriptions' (PhotoDescriptions.StoreOf), so a mark given in the Details
    // pane, in Files, in Media or on the map is read from the same place and a
    // later write never starts from an older copy. Used through MarkQueue.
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

    // Null, or the failure every description would meet as the model is set
    // up (no model chosen, a provider not on this machine). Read off the UI
    // thread. Unset, the model is taken as usable.
    public static Func<PhotoDescriptionFailure?>? PhotoDescriptionReadiness { get; set; }

    // Opens Deckle's settings where the model is chosen; unset when the app
    // has no such page.
    public static Action? OpenPhotoDescriptionSettings { get; set; }

    // The folders being described right now, for the host to say so when the
    // window closes.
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
