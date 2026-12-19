using System.Diagnostics;
using System.IO;
using Deckle.Anytype;
using Xunit;

namespace Deckle.Anytype.Tests;

[Trait("Category", "integration")]
public sealed class BackendRealProcessTests
{
    static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static readonly TimeSpan ExitBudget = TimeSpan.FromSeconds(10);

    [Fact]
    [Trait("Category", "regression")]
    public async Task Terminating_a_live_process_ends_it_and_reports_no_refusal()
    {
        using var dummy = DummyServe.Start();

        bool ended = dummy.Process.TryTerminate(out string exType, out string exMessage);

        Assert.True(ended);
        Assert.Equal("", exType);
        Assert.Equal("", exMessage);
        await dummy.Process.WaitForExitAsync(Ct).WaitAsync(ExitBudget, Ct);
        Assert.True(dummy.Process.HasExited);
    }

    [Fact]
    public async Task Terminating_a_process_that_already_exited_is_not_a_refusal()
    {
        using var dummy = DummyServe.Start();
        dummy.Kill();
        await dummy.Process.WaitForExitAsync(Ct).WaitAsync(ExitBudget, Ct);
        Assert.True(dummy.Process.HasExited);

        bool ended = dummy.Process.TryTerminate(out string exType, out string exMessage);

        Assert.True(ended);
        Assert.Equal("", exType);
        Assert.Equal("", exMessage);
    }

    [Fact]
    [Trait("Category", "regression")]
    public async Task A_replace_request_ends_a_real_trusted_process_and_spawns_nothing_when_not_provisioned()
    {
        using var dummy = DummyServe.Start();
        var provider = new FakeBackendProvider(dummy.ExecutablePath) { ActiveSpec = null };
        BackendReconciler reconciler = Create(provider);

        BackendReconciliationResult result = await reconciler.ReconcileAsync(
            BackendTriggers.StartFailed, Ct, replaceProcessId: dummy.Process.Id);

        Assert.Equal(BackendReplaceOutcome.Ended, result.Replacement?.Outcome);
        Assert.True(dummy.Process.HasExited);
        Assert.Equal(BackendStartOutcome.NotProvisioned, result.Outcome);
        Assert.Null(result.Process);
    }

    [Fact]
    [Trait("Category", "regression")]
    public async Task A_replace_request_leaves_a_real_process_running_when_its_path_is_not_trusted()
    {
        using var dummy = DummyServe.Start();
        string trusted = Path.Combine(dummy.Directory, "trusted-" + Path.GetFileName(dummy.ExecutablePath));
        var provider = new FakeBackendProvider(trusted) { ActiveSpec = null };
        BackendReconciler reconciler = Create(provider);

        BackendReconciliationResult result = await reconciler.ReconcileAsync(
            BackendTriggers.StartFailed, Ct, replaceProcessId: dummy.Process.Id);

        Assert.Equal(BackendReplaceOutcome.Declined, result.Replacement?.Outcome);
        Assert.False(dummy.Process.HasExited);
        Assert.Equal(BackendStartOutcome.NotProvisioned, result.Outcome);
    }

    private static BackendReconciler Create(FakeBackendProvider provider) => new(
        provider,
        new BackendProcessHost(),
        new ScriptedBackendListener(),
        new FakeBackendHealth(),
        new ImmediateBackendCoordinator(),
        new BackendTime());

    private sealed class DummyServe : IDisposable
    {
        public string Directory { get; }
        public string ExecutablePath { get; }
        public IBackendProcess Process { get; }

        private DummyServe(string directory, string executablePath, IBackendProcess process)
        {
            Directory = directory;
            ExecutablePath = executablePath;
            Process = process;
        }

        public static DummyServe Start()
        {
            string directory = Path.Combine(
                Path.GetTempPath(), "deckle-real-process-" + Guid.NewGuid().ToString("N"));
            System.IO.Directory.CreateDirectory(directory);
            string path = Path.Combine(
                directory, "deckle-wait-" + Guid.NewGuid().ToString("N")[..8] + ".exe");
            try
            {
                File.Copy(Path.Combine(Environment.SystemDirectory, "ping.exe"), path);
                IBackendProcess process = new BackendProcessHost().Spawn(
                        new BackendProcessSpec(path, "-n 120 127.0.0.1"), inRestart: false)
                    ?? throw new InvalidOperationException("the dummy process did not start");
                WaitForMainModule(process.Id);
                return new DummyServe(directory, path, process);
            }
            catch
            {
                TryDelete(directory);
                throw;
            }
        }

        private static void WaitForMainModule(int processId)
        {
            var sw = Stopwatch.StartNew();
            while (sw.Elapsed < TimeSpan.FromSeconds(2))
            {
                using var live = System.Diagnostics.Process.GetProcessById(processId);
                try
                {
                    if (live.MainModule?.FileName is not null) return;
                }
                catch (System.ComponentModel.Win32Exception ex) when (ex.NativeErrorCode == 299) { }
                Thread.Sleep(5);
            }
            throw new InvalidOperationException("the dummy process never listed its main module");
        }

        public void Kill()
        {
            try
            {
                using var live = System.Diagnostics.Process.GetProcessById(Process.Id);
                live.Kill();
            }
            catch (Exception ex) when (ex is ArgumentException or InvalidOperationException
                or System.ComponentModel.Win32Exception)
            {
            }
        }

        public void Dispose()
        {
            Kill();
            try { Process.WaitForExitAsync(CancellationToken.None).Wait(ExitBudget); }
            catch (Exception) { }
            Process.Dispose();
            TryDelete(Directory);
        }

        private static void TryDelete(string directory)
        {
            for (int attempt = 0; attempt < 20; attempt++)
            {
                try
                {
                    System.IO.Directory.Delete(directory, recursive: true);
                    return;
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    Thread.Sleep(100);
                }
            }
        }
    }
}
