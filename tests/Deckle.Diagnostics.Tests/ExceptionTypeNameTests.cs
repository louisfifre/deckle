using System.Text.RegularExpressions;
using Xunit;

namespace Deckle.Diagnostics.Tests;

[Trait("Category", "unit")]
public sealed class ExceptionTypeNameTests
{
    [Fact]
    public void The_name_carries_no_namespace()
    {
        Assert.Equal("InvalidOperationException", ExceptionTypeName.Of(new InvalidOperationException()));
        Assert.Equal("IOException", ExceptionTypeName.Of(new IOException()));
    }

    [Fact]
    public void No_exception_gives_an_empty_value_never_null()
    {
        Assert.Equal("", ExceptionTypeName.Of(null));
    }

    [Fact]
    public void An_absent_exception_takes_the_given_placeholder()
    {
        Assert.Equal("none", ExceptionTypeName.Of(null, "none"));
        Assert.Equal("IOException", ExceptionTypeName.Of(new IOException(), "none"));
    }

    private static readonly HashSet<(string Path, string Text)> NonExceptionReceivers =
    [
        ("Deckle.Browser.App/AccessibilityWalk.cs", "Element.GetType().Name"),
        ("Deckle.Browser.App/AccessibilityWalk.cs", "el.GetType().Name"),
        ("Deckle.Browser.App/AccessibilityWalk.cs", "c.GetType().Name"),
        ("Deckle.Core/Interop/UIAutomation.cs", "pw?.GetType().Name"),
        ("Deckle.Diagnostics/DispatchEventListener.cs", "sink.GetType().Name"),
        ("Deckle.Diagnostics.Telemetry/TelemetryListenerBootstrap.cs", "sink.GetType().Name"),
        ("Deckle.Lighting.Ambient/Engine/AmbientEngine.Lifecycle.cs", "_output.GetType().Name"),
        ("Deckle.Lighting.Ambient/Engine/AmbientEngine.Lifecycle.cs", "_output!.GetType().Name"),
        ("Deckle.Llm.Rewrite/Engine/RewriteService.cs", "engine.GetType().Name"),
        ("Deckle.Mail.Hub/Views/MailWindow.xaml.cs", "source.GetType().Name"),
        ("Deckle.Paste/PasteSaver.cs", "content.GetType().Name"),
        ("Deckle.Shell.TrayMenu/TrayMenuHost.Items.cs", "entry.GetType().Name"),
    ];

    private static readonly HashSet<(string Path, string Text)> ProjectsWithoutDiagnostics =
    [
        ("Deckle.Browser/BlockerOffSites.cs", "ex.GetType().Name"),
        ("Deckle.Browser/Bookmarks.cs", "ex.GetType().Name"),
        ("Deckle.Core/Interop/UIAutomation.cs", "ex.GetType().Name"),
        ("Deckle.Core/Interop/UIAutomation.Text.cs", "ex.GetType().Name"),
        ("Deckle.Core/Io/Downloader.cs", "ex.GetType().Name"),
        ("Deckle.Core/JsonSettingsStore.cs", "writeEx.GetType().Name"),
        ("Deckle.Core/JsonSettingsStore.cs", "ex.GetType().Name"),
        ("Deckle.Core/JsonSettingsStore.cs", "error.GetType().Name"),
        ("Deckle.Installer/InstallLog.cs", "ex.GetType().Name"),
    ];

    [Fact]
    [Trait("Category", "contract")]
    public void No_exception_type_name_is_computed_by_hand()
    {
        string src = Path.Combine(RepoRoot(), "src");
        string own = Path.Combine(src, "Deckle.Diagnostics", "ExceptionTypeName.cs");
        var offenders = new List<string>();
        var byHand = new Regex(@"([A-Za-z_][\w.!?]*)?\.?GetType\(\)\s*\??\.\s*(Name|FullName)\b", RegexOptions.Compiled);

        foreach (string file in Directory.EnumerateFiles(src, "*.cs", SearchOption.AllDirectories))
        {
            if (file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}")
                || file.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}")
                || string.Equals(file, own, StringComparison.OrdinalIgnoreCase))
                continue;

            string relative = Path.GetRelativePath(src, file).Replace('\\', '/');
            string[] lines = File.ReadAllLines(file);
            for (int i = 0; i < lines.Length; i++)
                foreach (Match match in byHand.Matches(lines[i]))
                    if (match.Groups[2].Value == "FullName"
                        || (!NonExceptionReceivers.Contains((relative, match.Value)) && !ProjectsWithoutDiagnostics.Contains((relative, match.Value))))
                        offenders.Add($"{relative}:{i + 1}: {match.Value}");
        }

        Assert.True(offenders.Count == 0,
            "Use ExceptionTypeName.Of(ex) for an exception's type name, or list a receiver that is not an exception:\n" + string.Join("\n", offenders));
    }

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Directory.Packages.props")))
            dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("repository root not found");
    }
}
