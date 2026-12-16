using Deckle.Core;
using Deckle.Shell;
using Xunit;

namespace Deckle.Shell.Tests;

public sealed class TrayIconTipTests
{
    [Theory]
    [Trait("Category", "unit")]
    [InlineData(true)]
    [InlineData(false)]
    public void TheTipIsTheAppNameWhateverTheRecordingState(bool isRecording)
    {
        var shell = new RecordingShell();
        var registration = new TrayIconRegistration(new IntPtr(0x10), shell);
        registration.Add();
        var manager = new TrayIconManager("Deckle");
        manager.UseRegistration(registration);

        manager.UpdateStatus(isRecording);

        Assert.Equal("Deckle", shell.Sent[^1].szTip);
    }

    private sealed class RecordingShell : INotifyIconApi
    {
        public List<NOTIFYICONDATA> Sent { get; } = [];

        public bool Notify(uint message, ref NOTIFYICONDATA data)
        {
            Sent.Add(data);
            return true;
        }

        public int LastError => 0;
    }
}
