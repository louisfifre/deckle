using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Deckle.Catalog;
using Deckle.Localization;

namespace Deckle.Llm.Rewrite.Views;

public sealed partial class LlmDictationSection : UserControl
{
    private const string Module = "Deckle.Llm.Rewrite.Views";

    private const int SecondStepChars = 2000;

    private const double StepRowMinHeight = 64;

    private bool _loading;

    private readonly List<NumberBox> _lengthBoxes = new();

    private bool _syncingLengths;

    private readonly List<FrameworkElement> _blockFields = new();

    public LlmDictationSection()
    {
        InitializeComponent();
    }

    private static LlmSettings Settings => LlmSettingsService.Instance.Current;
    private static DictationRewriteSettings Dictation => Settings.Dictation;

    private static bool TranscriptionStreams => LlmSettingsModule.TranscriptionStreams?.Invoke() ?? true;

    private static bool RewritesWhileSpeaking => TranscriptionStreams && Dictation.RewriteWhileSpeaking;

    public void Reload()
    {
        _loading = true;
        EnableToggle.IsOn = Dictation.Enabled;
        WhileSpeakingToggle.IsOn = Dictation.RewriteWhileSpeaking;
        _loading = false;
        RebuildSteps();
    }

    private void WhileSpeakingToggle_Toggled(object sender, RoutedEventArgs e)
    {
        if (_loading || WhileSpeakingToggle.IsOn == Dictation.RewriteWhileSpeaking) return;
        Dictation.RewriteWhileSpeaking = WhileSpeakingToggle.IsOn;
        LlmSettingsService.Instance.Save();
        ApplyState();
    }

    private void EnableToggle_Toggled(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        Dictation.Enabled = EnableToggle.IsOn;
        LlmSettingsService.Instance.Save();
        ApplyState();
    }

    private void AddStep_Click(object sender, RoutedEventArgs e)
    {
        if (NextStep() is not var (index, chars)) return;

        List<RewriteStep> steps = Dictation.Steps;
        string profileId = (Settings.Profiles.FirstOrDefault(p => !steps.Any(step => step.ProfileId == p.Id))
            ?? Settings.Profiles.FirstOrDefault())?.Id ?? "";
        steps.Insert(index, new RewriteStep { ProfileId = profileId, FromChars = chars, BlockChars = steps[index - 1].BlockChars });
        LlmSettingsService.Instance.Save();
        RebuildSteps();
    }

    private static (int Index, int Chars)? NextStep()
    {
        List<RewriteStep> steps = Dictation.Steps;
        int last = steps[^1].FromChars;
        if (last == 0) return (steps.Count, SecondStepChars);
        if (last < DictationRewriteSettings.MaxChars) return (steps.Count, DictationRewriteSettings.Snap(last * 2));

        (int Index, int Chars)? widest = null;
        int widestGap = 0;
        for (int i = 1; i < steps.Count; i++)
        {
            int low = steps[i - 1].FromChars, high = steps[i].FromChars;
            int chars = DictationRewriteSettings.Snap((low + high) / 2.0);
            if (chars > low && chars < high && high - low > widestGap)
            {
                widest = (i, chars);
                widestGap = high - low;
            }
        }
        return widest;
    }

    private void RebuildSteps()
    {
        StepRows.Children.Clear();
        StepRows.RowDefinitions.Clear();
        _lengthBoxes.Clear();
        _blockFields.Clear();
        List<RewriteStep> steps = Dictation.Steps;
        for (int i = 0; i < steps.Count; i++)
        {
            StepRows.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto, MinHeight = StepRowMinHeight });
            AddStepRow(i);
        }

        UpdateLengthBounds();
        ApplyState();
    }

    private void ApplyState()
    {
        StepsPanel.Visibility = Dictation.Enabled ? Visibility.Visible : Visibility.Collapsed;
        WhileSpeakingCard.Visibility = Dictation.Enabled && TranscriptionStreams ? Visibility.Visible : Visibility.Collapsed;
        Visibility blocks = RewritesWhileSpeaking ? Visibility.Visible : Visibility.Collapsed;
        foreach (FrameworkElement field in _blockFields) field.Visibility = blocks;
        AddStepButton.IsEnabled = NextStep() is not null;
        RefreshTimeline();
    }

    private void RefreshTimeline()
    {
        List<RewriteProfile> profiles = Settings.Profiles;
        Timeline.Show(StepTimelineLayout.For(
            Dictation,
            id => profiles.Find(p => p.Id == id)?.Name,
            TranscriptionStreams));
    }

    private void UpdateLengthBounds()
    {
        List<RewriteStep> steps = Dictation.Steps;
        _syncingLengths = true;
        try
        {
            for (int i = 0; i < _lengthBoxes.Count && i < steps.Count; i++)
            {
                NumberBox box = _lengthBoxes[i];
                box.Minimum = i > 0 ? DictationRewriteSettings.Above(steps[i - 1].FromChars) : 0;
                box.Maximum = i + 1 < steps.Count
                    ? Math.Max(box.Minimum, DictationRewriteSettings.Below(steps[i + 1].FromChars))
                    : DictationRewriteSettings.MaxChars;
                SetGrain(box, steps[i].FromChars);
            }
        }
        finally { _syncingLengths = false; }
    }

    private void AddStepRow(int index)
    {
        RewriteStep step = Dictation.Steps[index];
        bool alone = Dictation.Steps.Count == 1;

        var profileCombo = new ComboBox { VerticalAlignment = VerticalAlignment.Center };
        AutomationProperties.SetName(profileCombo, Loc.GetFrom(Module, "LlmStep_ProfileName"));
        foreach (RewriteProfile profile in Settings.Profiles)
            profileCombo.Items.Add(new ComboBoxItem { Content = profile.Name, Tag = profile.Id });
        profileCombo.SelectedIndex = Settings.Profiles.FindIndex(p => p.Id == step.ProfileId);
        profileCombo.SelectionChanged += (_, _) =>
        {
            if (profileCombo.SelectedItem is not ComboBoxItem { Tag: string id } || id == step.ProfileId) return;
            step.ProfileId = id;
            LlmSettingsService.Instance.Save();
            RefreshTimeline();
        };

        var length = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, VerticalAlignment = VerticalAlignment.Center };
        TextBlock words = Caption(CharactersText(step.FromChars));
        words.TextWrapping = TextWrapping.Wrap;
        length.Children.Add(Caption(Loc.GetFrom(Module, "LlmStep_From")));
        length.Children.Add(BuildLengthBox(step, words));

        var blocks = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            VerticalAlignment = VerticalAlignment.Center,
            Visibility = RewritesWhileSpeaking ? Visibility.Visible : Visibility.Collapsed,
        };
        blocks.Children.Add(Caption(Loc.GetFrom(Module, "LlmStep_InBlocksOf")));
        blocks.Children.Add(BuildBlockBox(step));
        _blockFields.Add(blocks);

        var remove = new Button
        {
            Content = new FontIcon { Glyph = (string)Application.Current.Resources["Icon.Delete"], FontSize = 14 },
            VerticalAlignment = VerticalAlignment.Center,
            Opacity = alone ? 0 : 1,
            IsHitTestVisible = !alone,
            IsTabStop = !alone,
        };
        if (alone) AutomationProperties.SetAccessibilityView(remove, Microsoft.UI.Xaml.Automation.Peers.AccessibilityView.Raw);
        string removeName = Loc.GetFrom(Module, "LlmStep_RemoveName");
        AutomationProperties.SetName(remove, removeName);
        ToolTipService.SetToolTip(remove, removeName);
        remove.Click += (_, _) =>
        {
            if (Dictation.Steps.Count < 2) return;
            Dictation.Steps.Remove(step);
            LlmSettingsService.Instance.Save();
            RebuildSteps();
        };
        var divider = ThemedElement.Create<Border>("BorderBrush", "CardStrokeColorDefaultBrush");
        divider.BorderThickness = new Thickness(0, 1, 0, 0);
        divider.Margin = new Thickness(-StepRows.Padding.Left, 0, -StepRows.Padding.Right, 0);
        Grid.SetColumnSpan(divider, StepRows.ColumnDefinitions.Count);
        Place(divider, 0);
        profileCombo.HorizontalAlignment = HorizontalAlignment.Stretch;
        Place(profileCombo, 0);
        Place(length, 1);
        Place(words, 2);
        Place(blocks, 3);
        Place(remove, 4);

        void Place(FrameworkElement element, int column)
        {
            Grid.SetRow(element, index);
            Grid.SetColumn(element, column);
            StepRows.Children.Add(element);
        }
    }

    private static string CharactersText(int chars) =>
        string.Format(
            System.Globalization.CultureInfo.CurrentCulture,
            Loc.GetFrom(Module, "LlmStep_Characters_Format"),
            DictationRewriteSettings.ApproximateWords(chars).ToString("N0", System.Globalization.CultureInfo.CurrentCulture));

    private NumberBox BuildLengthBox(RewriteStep step, TextBlock words)
    {
        NumberBox lengthBox = NewNumberBox(step.FromChars);
        AutomationProperties.SetName(lengthBox, Loc.GetFrom(Module, "LlmStep_LengthName"));
        _lengthBoxes.Add(lengthBox);

        lengthBox.ValueChanged += (_, _) =>
        {
            if (_syncingLengths) return;
            int chars = double.IsNaN(lengthBox.Value)
                ? step.FromChars
                : Math.Clamp(DictationRewriteSettings.Snap(lengthBox.Value),
                    (int)lengthBox.Minimum, (int)lengthBox.Maximum);
            if (lengthBox.Value != chars)
            {
                _syncingLengths = true;
                try { lengthBox.Value = chars; }
                finally { _syncingLengths = false; }
            }
            if (chars == step.FromChars) return;

            step.FromChars = chars;
            words.Text = CharactersText(chars);
            LlmSettingsService.Instance.Save();
            UpdateLengthBounds();
            ApplyState();
        };
        return lengthBox;
    }

    private NumberBox BuildBlockBox(RewriteStep step)
    {
        var blockBox = NewNumberBox(step.BlockChars);
        blockBox.Minimum = DictationRewriteSettings.MinBlockChars;
        blockBox.Maximum = DictationRewriteSettings.MaxBlockChars;
        SetGrain(blockBox, step.BlockChars);
        AutomationProperties.SetName(blockBox, Loc.GetFrom(Module, "LlmStep_BlockName"));

        blockBox.ValueChanged += (_, _) =>
        {
            if (_syncingLengths) return;
            int chars = double.IsNaN(blockBox.Value)
                ? step.BlockChars
                : DictationRewriteSettings.SnapBlock(blockBox.Value);
            if (blockBox.Value != chars)
            {
                _syncingLengths = true;
                try { blockBox.Value = chars; }
                finally { _syncingLengths = false; }
            }
            if (chars == step.BlockChars) return;

            step.BlockChars = chars;
            SetGrain(blockBox, chars);
            LlmSettingsService.Instance.Save();
            RefreshTimeline();
        };
        return blockBox;
    }

    private static NumberBox NewNumberBox(int value) => new()
    {
        Value = value,
        SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Compact,
        ValidationMode = NumberBoxValidationMode.InvalidInputOverwritten,
        MinWidth = 96,
        VerticalAlignment = VerticalAlignment.Center,
        NumberFormatter = new Windows.Globalization.NumberFormatting.DecimalFormatter
        {
            IntegerDigits = 1,
            FractionDigits = 0,
            IsGrouped = false,
        },
    };

    private static void SetGrain(NumberBox box, int chars)
    {
        int grain = DictationRewriteSettings.GrainAt(chars);
        box.SmallChange = grain;
        box.LargeChange = grain * 10;
    }

    private static TextBlock Caption(string text) => new()
    {
        Text = text,
        VerticalAlignment = VerticalAlignment.Center,
    };

    private void ResetSection_Click(object sender, RoutedEventArgs e)
    {
        bool enabled = Dictation.Enabled;
        Settings.Dictation = new DictationRewriteSettings();
        LlmSettingsNormalizer.NormalizeDictation(Settings);
        Settings.Dictation.Enabled = enabled;
        LlmSettingsService.Instance.Save();
        Reload();
    }
}
