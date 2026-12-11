using Deckle.Core;
using Deckle.Shell;
using Xunit;

namespace Deckle.Shell.Tests;

public sealed class TrayIconRegistrationTests
{
    private static readonly IntPtr Window        = new(0x10);
    private static readonly IntPtr IdleIcon      = new(0x20);
    private static readonly IntPtr RecordingIcon = new(0x30);

    private const uint AllFields = NativeMethods.NIF_MESSAGE | NativeMethods.NIF_ICON | NativeMethods.NIF_TIP;

    [Fact]
    [Trait("Category", "unit")]
    public void TheAddCarriesTheCallbackMessageTheIconAndTheTip()
    {
        var shell = new FakeShell();
        var registration = new TrayIconRegistration(Window, shell);
        registration.Update("Deckle — Ready", IdleIcon);

        Assert.Equal(TrayIconReaddOutcome.Added, registration.Add());

        (uint message, NOTIFYICONDATA data) = Assert.Single(shell.Sent);
        Assert.Equal(NativeMethods.NIM_ADD, message);
        Assert.Equal(Window, data.hWnd);
        Assert.Equal(TrayIconRegistration.IconId, data.uID);
        Assert.Equal(AllFields, data.uFlags);
        Assert.Equal(NativeMethods.WM_TRAY, data.uCallbackMessage);
        Assert.Equal(IdleIcon, data.hIcon);
        Assert.Equal("Deckle — Ready", data.szTip);
    }

    [Fact]
    [Trait("Category", "unit")]
    public void AStatusSetBeforeTheAddIsKeptForItNotSentAhead()
    {
        var shell = new FakeShell();
        var registration = new TrayIconRegistration(Window, shell);

        registration.Update("Deckle — Dictation not set up", IdleIcon);

        Assert.Empty(shell.Sent);
        Assert.Equal("Deckle — Dictation not set up", registration.Tip);
        Assert.Equal(IdleIcon, registration.Icon);
    }

    [Fact]
    [Trait("Category", "unit")]
    public void AStatusUpdateAfterTheAddModifiesTheIconAndTheTipOnly()
    {
        var shell = new FakeShell();
        var registration = new TrayIconRegistration(Window, shell);
        registration.Add();

        registration.Update("Deckle — Recording", RecordingIcon);

        (uint message, NOTIFYICONDATA data) = shell.Sent[^1];
        Assert.Equal(NativeMethods.NIM_MODIFY, message);
        Assert.Equal(NativeMethods.NIF_ICON | NativeMethods.NIF_TIP, data.uFlags);
        Assert.Equal(RecordingIcon, data.hIcon);
        Assert.Equal("Deckle — Recording", data.szTip);
    }

    [Fact]
    [Trait("Category", "unit")]
    public void TheTipIsCutToWhatTheShellCanHold()
    {
        var shell = new FakeShell();
        var registration = new TrayIconRegistration(Window, shell);

        registration.Update(new string('x', 200), IdleIcon);

        Assert.Equal(TrayIconRegistration.MaxTipLength, registration.Tip.Length);
    }

    [Fact]
    [Trait("Category", "regression")]
    public void ATaskbarRecreationAddsTheIconBackWithItsLastStatus()
    {
        var shell = new FakeShell();
        var registration = new TrayIconRegistration(Window, shell);
        registration.Update("Deckle — Ready", IdleIcon);
        registration.Add();
        registration.Update("Deckle — Recording", RecordingIcon);
        shell.Sent.Clear();

        Assert.Equal(TrayIconReaddOutcome.Added, registration.Readd());

        (uint message, NOTIFYICONDATA data) = Assert.Single(shell.Sent);
        Assert.Equal(NativeMethods.NIM_ADD, message);
        Assert.Equal(AllFields, data.uFlags);
        Assert.Equal(NativeMethods.WM_TRAY, data.uCallbackMessage);
        Assert.Equal(RecordingIcon, data.hIcon);
        Assert.Equal("Deckle — Recording", data.szTip);
        Assert.True(registration.IsAdded);
    }

    [Fact]
    [Trait("Category", "unit")]
    public void ARefusedReaddIsRetriedThenGivenUp()
    {
        var shell = new FakeShell { Refusing = true };
        var registration = new TrayIconRegistration(Window, shell);
        shell.Refusing = false;
        registration.Add();
        shell.Refusing = true;

        var outcomes = new List<TrayIconReaddOutcome>();
        for (int attempt = 0; attempt < TrayIconRegistration.MaxReaddAttempts; attempt++)
            outcomes.Add(registration.Readd());

        Assert.Equal(
            Enumerable.Repeat(TrayIconReaddOutcome.RetryLater, TrayIconRegistration.MaxReaddAttempts - 1)
                .Append(TrayIconReaddOutcome.GaveUp),
            outcomes);
        Assert.False(registration.IsAdded);
    }

    [Fact]
    [Trait("Category", "unit")]
    public void AReaddAcceptedAfterRefusalsEndsTheSequence()
    {
        var shell = new FakeShell();
        var registration = new TrayIconRegistration(Window, shell);
        registration.Add();
        shell.Refusing = true;
        registration.Readd();
        registration.Readd();
        shell.Refusing = false;

        Assert.Equal(TrayIconReaddOutcome.Added, registration.Readd());
        Assert.True(registration.IsAdded);
        Assert.Equal(3, registration.ReaddAttempts);

        registration.Readd();
        Assert.Equal(1, registration.ReaddAttempts);
    }

    [Fact]
    [Trait("Category", "regression")]
    public void AFirstAddTheShellRefusesIsRetriedUntilItIsTaken()
    {
        var shell = new FakeShell { Refusing = true };
        var registration = new TrayIconRegistration(Window, shell);
        registration.Update("Deckle — Ready", IdleIcon);

        Assert.Equal(TrayIconReaddOutcome.RetryLater, registration.Add());
        Assert.False(registration.IsAdded);
        Assert.Equal(TrayIconReaddOutcome.RetryLater, registration.Readd());

        shell.Refusing = false;
        Assert.Equal(TrayIconReaddOutcome.Added, registration.Readd());
        Assert.True(registration.IsAdded);
        Assert.Equal(3, registration.ReaddAttempts);
        Assert.Equal("Deckle — Ready", shell.Sent[^1].Data.szTip);
    }

    [Fact]
    [Trait("Category", "unit")]
    public void ARefusedFirstAddCountsAsTheFirstAttemptOfTheSequence()
    {
        var shell = new FakeShell { Refusing = true };
        var registration = new TrayIconRegistration(Window, shell);
        registration.Add();

        var outcomes = new List<TrayIconReaddOutcome>();
        for (int attempt = 1; attempt < TrayIconRegistration.MaxReaddAttempts; attempt++)
            outcomes.Add(registration.Readd());

        Assert.Equal(TrayIconReaddOutcome.GaveUp, outcomes[^1]);
        Assert.All(outcomes.SkipLast(1), outcome => Assert.Equal(TrayIconReaddOutcome.RetryLater, outcome));
    }

    [Fact]
    [Trait("Category", "unit")]
    public void AnEntryTheShellStillHoldsCountsAsAdded()
    {
        var shell = new FakeShell();
        var registration = new TrayIconRegistration(Window, shell);
        registration.Add();
        shell.RefusingAdd = true;

        Assert.Equal(TrayIconReaddOutcome.Added, registration.Readd());
        Assert.Equal(
            [NativeMethods.NIM_ADD, NativeMethods.NIM_ADD, NativeMethods.NIM_MODIFY],
            shell.Sent.Select(call => call.Message));
    }

    [Fact]
    [Trait("Category", "unit")]
    public void TheDeleteIsSentOnlyForAnEntryTheShellHolds()
    {
        var shell = new FakeShell();
        var registration = new TrayIconRegistration(Window, shell);

        registration.Delete();
        Assert.Empty(shell.Sent);

        registration.Add();
        registration.Delete();
        Assert.Equal(NativeMethods.NIM_DELETE, shell.Sent[^1].Message);
        Assert.False(registration.IsAdded);
    }

    private sealed class FakeShell : INotifyIconApi
    {
        public bool Refusing;
        public bool RefusingAdd;
        public List<(uint Message, NOTIFYICONDATA Data)> Sent { get; } = [];

        public bool Notify(uint message, ref NOTIFYICONDATA data)
        {
            Sent.Add((message, data));
            if (Refusing) return false;
            if (RefusingAdd && message == NativeMethods.NIM_ADD) return false;
            return true;
        }

        public int LastError => 0;
    }
}
