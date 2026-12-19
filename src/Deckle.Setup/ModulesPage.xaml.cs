using System;
using System.Collections.Generic;
using System.Linq;
using CommunityToolkit.WinUI.Controls;
using Deckle.Catalog;
using Deckle.Modules;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using Deckle.Localization;

namespace Deckle.Setup;

public sealed partial class ModulesPage : Page
{
    private SetupWindow? _setup;
    private readonly Dictionary<string, CheckBox> _boxes = new(StringComparer.Ordinal);
    private readonly Dictionary<string, SettingsCard> _cards = new(StringComparer.Ordinal);
    private HashSet<string> _selection = new(StringComparer.Ordinal);

    private bool _syncing;

    public ModulesPage()
    {
        InitializeComponent();
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        if (e.Parameter is not SetupWindow setup) return;

        _setup = setup;

        setup.SetStepHeader(
            Loc.Get("Setup_StepTitle_Modules"),
            Loc.Get("Setup_StepSubtitle_Modules"));
        setup.SetCurrentStep(SetupStep.Modules);
        setup.SetBackEnabled(false);
        setup.SetNextLabel(Loc.Get("Setup_NextLabel_Continue"));
        setup.SetNextEnabled(true);
        setup.SetNextVisible(true);
        setup.SetCancelVisible(true);
        setup.NextRequested += OnNextRequested;

        var catalog = ModuleRegistry.Modules;
        _selection = new HashSet<string>(
            ModuleGraph.WithoutUnmetDependencies(catalog, _setup.Context.SelectedModules),
            StringComparer.Ordinal);

        BuildModuleCards(catalog, setup.Context);
        RenderSelection();
        SyncSelectionToContext();
    }

    protected override void OnNavigatedFrom(NavigationEventArgs e)
    {
        if (_setup is not null) _setup.NextRequested -= OnNextRequested;
    }

    private void BuildModuleCards(IReadOnlyList<ModuleDescriptor> catalog, SetupContext context)
    {
        ModulesList.Children.Clear();
        _boxes.Clear();
        _cards.Clear();

        foreach (var module in catalog)
        {
            var box = new CheckBox { MinWidth = 0 };
            box.Checked   += (_, _) => OnBoxToggled(module.Id, isChecked: true);
            box.Unchecked += (_, _) => OnBoxToggled(module.Id, isChecked: false);
            _boxes[module.Id] = box;

            var cost = new TextBlock
            {
                Text              = DescribeCost(context, module.Id),
                Style             = (Style)Resources["ModuleCostTextStyle"],
                VerticalAlignment = VerticalAlignment.Center,
            };

            var card = new SettingsCard
            {
                Header      = Loc.Get($"Setup_Module_{module.Id}_Label"),
                Description = DescribeModule(module),
                HeaderIcon  = new FontIcon { Glyph = module.Glyph },
                Content     = new StackPanel
                {
                    Orientation       = Orientation.Horizontal,
                    Spacing           = 16,
                    VerticalAlignment = VerticalAlignment.Center,
                    Children          = { cost, box },
                },
            };
            _cards[module.Id] = card;
            ModulesList.Children.Add(card);
        }
    }

    private void RenderSelection()
    {
        _syncing = true;
        try
        {
            var catalog = ModuleRegistry.Modules;
            foreach (var (moduleId, box) in _boxes)
            {
                box.IsChecked = _selection.Contains(moduleId);
                _cards[moduleId].IsEnabled = ModuleGraph.DependenciesMet(catalog, _selection, moduleId);
            }
        }
        finally
        {
            _syncing = false;
        }
    }

    private static string DescribeModule(ModuleDescriptor module)
    {
        string description = Loc.Get($"Setup_Module_{module.Id}_Description");
        if (module.DependsOn.Count == 0) return description;

        string needs = string.Join(", ", module.DependsOn.Select(id => Loc.Get($"Setup_Module_{id}_Label")));
        return Loc.Format("Setup_Module_Requires_Format", description, needs);
    }

    private static string DescribeCost(SetupContext context, string moduleId) =>
        InstallPlan.PendingBytesFor(context, moduleId) switch
        {
            null => Loc.Get("Setup_Module_NoDownload"),
            0    => Loc.Get("Setup_Module_Installed"),
            long bytes => Loc.Format("Setup_Module_Download_Format", ByteSizeFormatter.Format(bytes)),
        };

    private void OnBoxToggled(string id, bool isChecked)
    {
        if (_syncing) return;

        var catalog = ModuleRegistry.Modules;
        _selection = new HashSet<string>(
            isChecked
                ? ModuleGraph.WithDependencies(catalog, _selection, id)
                : ModuleGraph.WithoutDependents(catalog, _selection, id),
            StringComparer.Ordinal);

        RenderSelection();
        SyncSelectionToContext();
    }

    private void SyncSelectionToContext()
    {
        if (_setup is null) return;
        _setup.Context.SelectedModules = new HashSet<string>(_selection, StringComparer.Ordinal);

        _setup.SetTotalEstimate(InstallPlan.DescribeTotal(_setup.Context));
    }

    private void OnNextRequested()
    {
        if (_setup is null) return;

        if (_setup.Context.InstallMode)
        {
            _setup.Body.Navigate(typeof(FoldersPage), _setup);
            return;
        }

        ModulePresence.Save(_selection.ToList());

        bool anythingToInstall = InstallPlan.Build(_setup.Context).Any(i => !i.IsInstalled());
        if (anythingToInstall)
            _setup.Body.Navigate(typeof(InstallingPage), _setup);
        else
            _setup.Complete(true);
    }
}
