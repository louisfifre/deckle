using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;
using static Deckle.Folders.ShellFileOperationInterop;

namespace Deckle.Folders;

// IFileOperation needs an STA thread, and an error from PreDeleteItem cancels the whole operation and all pending items.
public sealed partial class ShellRecycleBin : IRecycleBin
{
    private const uint Flags = FOFX_RECYCLEONDELETE | FOF_ALLOWUNDO | FOF_NOCONFIRMATION
                             | FOF_WANTNUKEWARNING | FOF_NOERRORUI | FOF_SILENT;

    public void Recycle(IReadOnlyList<string> paths, Action<int, RecycleOutcome> onEach, CancellationToken cancel)
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                for (int i = 0; i < paths.Count; i++)
                {
                    onEach(i, cancel.IsCancellationRequested ? new RecycleOutcome(RecycleStatus.NotDone) : RecycleOneSafely(paths[i]));
                }
            }
            catch (Exception ex)
            {
                failure = ex;
            }
        })
        {
            IsBackground = true,
            Name = "Folders recycle bin",
        };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (failure is not null) throw new InvalidOperationException("The recycle thread failed.", failure);
    }

    private static RecycleOutcome RecycleOneSafely(string path)
    {
        try
        {
            return RecycleOne(path);
        }
        catch (Exception ex)
        {
            return Refused("exception", ex.HResult, RecycleStatus.Failed);
        }
    }

    private static RecycleOutcome RecycleOne(string path)
    {
        if (!Exists(path)) return new RecycleOutcome(RecycleStatus.Missing);

        int hr = SHCreateItemFromParsingName(path, 0, in IID_IShellItem, out nint item);
        if (hr < 0) return Refused("shell-item", hr, RecycleStatus.Failed);

        nint opPtr = 0;
        try
        {
            hr = CoCreateInstance(in CLSID_FileOperation, 0, CLSCTX_INPROC_SERVER, in IID_IFileOperation, out opPtr);
            if (hr < 0) return Refused("file-operation", hr, RecycleStatus.Failed);

            var wrappers = new StrategyBasedComWrappers();
            var operation = (IFileOperation)wrappers.GetOrCreateObjectForComInstance(opPtr, CreateObjectFlags.UniqueInstance);
            var sink = new DeleteSink(wrappers);

            operation.SetOperationFlags(Flags);
            operation.Advise(sink, out uint cookie);
            operation.DeleteItem(item, 0);
            int performed = operation.PerformOperations();
            operation.Unadvise(cookie);

            bool stillThere = Exists(path);
            if (sink.Recycled && !stillThere)
                return new RecycleOutcome(RecycleStatus.Recycled, 0, sink.RecycledPath);
            if (stillThere)
            {
                return sink.Refused
                    ? Refused("not-recyclable", HR_CANCELLED, RecycleStatus.Refused)
                    : Refused("shell-error", performed < 0 ? performed : sink.DeleteResult, RecycleStatus.Failed);
            }
            DeckleFoldersSource.Log.ItemDeletedForGood(Path.GetExtension(path).ToLowerInvariant());
            return new RecycleOutcome(RecycleStatus.DeletedForGood, sink.DeleteResult);
        }
        catch (COMException ex)
        {
            return Refused("shell-error", ex.HResult, RecycleStatus.Failed);
        }
        finally
        {
            if (opPtr != 0) Marshal.Release(opPtr);
            Marshal.Release(item);
        }
    }

    private static bool Exists(string path) => File.Exists(path) || Directory.Exists(path);

    private static RecycleOutcome Refused(string reason, int hr, RecycleStatus status)
    {
        DeckleFoldersSource.Log.RecycleRefused(reason, hr);
        return new RecycleOutcome(status, hr);
    }

    [GeneratedComClass]
    private sealed partial class DeleteSink(StrategyBasedComWrappers wrappers) : IFileOperationProgressSink
    {
        public bool Refused { get; private set; }
        public bool Recycled { get; private set; }
        public int DeleteResult { get; private set; }
        public string? RecycledPath { get; private set; }

        public int PreDeleteItem(uint dwFlags, nint psiItem)
        {
            if ((dwFlags & TSF_DELETE_RECYCLE_IF_POSSIBLE) != 0) return S_OK;
            Refused = true;
            return HR_CANCELLED;
        }

        public int PostDeleteItem(uint dwFlags, nint psiItem, int hrDelete, nint psiNewlyCreated)
        {
            DeleteResult = hrDelete;
            if (hrDelete < 0 || psiNewlyCreated == 0) return S_OK;
            Recycled = true;
            RecycledPath = PathOf(psiNewlyCreated);
            return S_OK;
        }

        private string? PathOf(nint shellItem)
        {
            try
            {
                var item = (IShellItem)wrappers.GetOrCreateObjectForComInstance(shellItem, CreateObjectFlags.UniqueInstance);
                item.GetDisplayName(SIGDN_FILESYSPATH, out nint name);
                try { return Marshal.PtrToStringUni(name); }
                finally { Marshal.FreeCoTaskMem(name); }
            }
            catch (COMException)
            {
                return null;
            }
        }

        public int StartOperations() => S_OK;
        public int FinishOperations(int hrResult) => S_OK;
        public int PreRenameItem(uint dwFlags, nint psiItem, nint pszNewName) => S_OK;
        public int PostRenameItem(uint dwFlags, nint psiItem, nint pszNewName, int hrRename, nint psiNewlyCreated) => S_OK;
        public int PreMoveItem(uint dwFlags, nint psiItem, nint psiDestinationFolder, nint pszNewName) => S_OK;
        public int PostMoveItem(uint dwFlags, nint psiItem, nint psiDestinationFolder, nint pszNewName, int hrMove, nint psiNewlyCreated) => S_OK;
        public int PreCopyItem(uint dwFlags, nint psiItem, nint psiDestinationFolder, nint pszNewName) => S_OK;
        public int PostCopyItem(uint dwFlags, nint psiItem, nint psiDestinationFolder, nint pszNewName, int hrCopy, nint psiNewlyCreated) => S_OK;
        public int PreNewItem(uint dwFlags, nint psiDestinationFolder, nint pszNewName) => S_OK;
        public int PostNewItem(uint dwFlags, nint psiDestinationFolder, nint pszNewName, nint pszTemplateName, uint dwFileAttributes, int hrNew, nint psiNewItem) => S_OK;
        public int UpdateProgress(uint iWorkTotal, uint iWorkSoFar) => S_OK;
        public int ResetTimer() => S_OK;
        public int PauseTimer() => S_OK;
        public int ResumeTimer() => S_OK;
    }
}
