using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Deckle.Anytype;
using Deckle.Core;
using Deckle.Modules;
using Deckle.Transcription;
using Deckle.Transcription.Parakeet;
using Deckle.Vad;
using Deckle.Localization;

namespace Deckle.Setup;

public static class InstallPlan
{
    public const string ParakeetModelItemId = "parakeet-model";
    public const string SileroItemId        = "silero-vad";
    public const string AnytypeItemId       = "anytype-cli";

    public static bool HasPendingWork(SetupContext context)
    {
        foreach (InstallItem item in Build(context))
        {
            if (!item.IsInstalled()) return true;
        }
        return false;
    }

    internal static long PendingBytes(SetupContext context)
    {
        long pending = 0;
        foreach (InstallItem item in Build(context))
        {
            if (!item.IsInstalled()) pending += item.SizeBytes;
        }
        return pending;
    }

    internal static string DescribeTotal(SetupContext context)
    {
        long pending = PendingBytes(context);
        return pending > 0
            ? Loc.Format("Setup_TotalEstimate_Pending_Format", ByteSizeFormatter.Format(pending))
            : Loc.Get("Setup_TotalEstimate_NothingPending");
    }

    internal static IReadOnlyList<InstallItem> Build(SetupContext context)
    {
        var items = new List<InstallItem>();

        foreach (string moduleId in ModulesInInstallOrder)
        {
            if (context.SelectedModules.Contains(moduleId))
                items.AddRange(ItemsFor(context, moduleId));
        }

        return items;
    }

    internal static long? PendingBytesFor(SetupContext context, string moduleId)
    {
        IReadOnlyList<InstallItem> items = ItemsFor(context, moduleId);
        if (items.Count == 0) return null;

        long pending = 0;
        foreach (InstallItem item in items)
        {
            if (!item.IsInstalled()) pending += item.SizeBytes;
        }
        return pending;
    }

    private static readonly string[] ModulesInInstallOrder =
    [
        ModuleIds.Transcription,
        ModuleIds.Autocorrect,
        ModuleIds.Anytype,
    ];

    private static IReadOnlyList<InstallItem> ItemsFor(SetupContext context, string moduleId)
    {
        var items = new List<InstallItem>();

        if (moduleId == ModuleIds.Transcription)
        {
            if (ParakeetModelItemFor(context) is { } model) items.Add(model);
            items.Add(SileroItem());
        }
        else if (moduleId == ModuleIds.Anytype)
        {
            items.Add(AnytypeItem());
        }

        return items;
    }

    private readonly record struct ModelSite(string ConfiguredDirectory, string ModelsDirectory, ParakeetEncoderPrecision Precision);

    private static ModelSite SiteOf(SetupContext context)
    {
        if (context.InstallMode)
            return new("", Path.Combine(context.DataDirectory, "models"), new EngineSettings().ParakeetEncoder);

        TranscriptionSettingsService settings = TranscriptionSettingsService.Instance;
        EngineSettings engine = settings.Current.Engine;
        return new(engine.ParakeetModelDirectory, settings.ResolveModelsDirectory(), engine.ParakeetEncoder);
    }

    private static InstallItem? ParakeetModelItemFor(SetupContext context)
    {
        ModelSite site = SiteOf(context);
        if (!string.IsNullOrWhiteSpace(site.ConfiguredDirectory)) return null;

        return ParakeetModelItem(
            ParakeetModelFiles.Resolve("", site.ModelsDirectory).Directory,
            site.Precision);
    }

    public static bool IsParakeetModelPending(SetupContext context) =>
        Build(context).Any(item => item.Id == ParakeetModelItemId && !item.IsInstalled());

    internal static InstallItem ParakeetModelItem(string modelFolder, ParakeetEncoderPrecision precision) => new()
    {
        Id          = ParakeetModelItemId,
        DisplayName = Loc.Get("Setup_Item_ParakeetModel"),
        SizeBytes   = ParakeetModelCatalog.TotalBytesFor(precision),
        IsInstalled = () => ParakeetModelCatalog.IsInstalled(modelFolder, precision),
        RunAsync    = (progress, ct) => ParakeetModelCatalog.ProvisionAsync(modelFolder, precision, progress, ct),
    };
    private static InstallItem SileroItem() => new()
    {
        Id          = SileroItemId,
        DisplayName = Loc.Get("Setup_Item_SileroVad"),
        SizeBytes   = SileroVadModel.SizeBytes,
        IsInstalled = () => SileroVadModel.IsInstalled(AppPaths.ModelsDirectory),
        RunAsync    = (progress, ct) =>
            SileroVadModel.ProvisionAsync(AppPaths.ModelsDirectory, progress, ct),
    };

    private static InstallItem AnytypeItem() => new()
    {
        Id          = AnytypeItemId,
        DisplayName = BackendInstallation.CurrentBundle.DisplayName,
        SizeBytes   = BackendInstallation.CurrentBundle.SizeBytes,
        IsInstalled = BackendInstallation.IsInstalled,
        RunAsync    = BackendInstallation.ProvisionAsync,
    };
}
