using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using CommunityToolkit.WinUI.Controls;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Deckle.Localization;

namespace Deckle.Llm.Rewrite.Views;

// ─── Dictation section of LlmPage: the dictation steps ─────────────────────
//
// specs/dictation/deckle-dictation.md. "Rewrite dictations" alone;
// while it is on, one fold whose header holds "Rewrite while I speak" (one
// switch for every step, on streaming transcription only) and whose rows are
// the timeline (RewriteStepTimeline, which shows and never writes), one row
// per step (LlmSettings.Dictation.Steps), then "Add a step". A step row holds
// its profile, its length and, while rewriting as the person speaks, its
// block size. Every row reads "From" and a length, the first one too (0: from
// the beginning).
//
// The steps are kept in the order of their lengths, and that order is the
// only one: nothing moves a step by hand. Any step can be removed while two
// or more exist; the others keep their own lengths, so removing the first
// makes the next one the first, from where it already started (a dictation
// shorter than it is no longer rewritten, which its "From" and the timeline
// say). A single step has no remove button, since one step always exists.
//
// The lists depend on the defined profiles: the host must call Reload() after
// any mutation of the Profiles section so added, renamed or removed profiles
// show up here. It also depends on the transcription strategy, which lives in
// another module: the host gives it through LlmSettingsModule.TranscriptionStreams,
// and Reload reads it again on every navigation.
//
// Each length field is bounded by its neighbours, so a step stops short of
// them rather than pushing one out of order.
public sealed partial class LlmDictationSection : UserControl
{
    private const string Module = "Deckle.Llm.Rewrite.Views";

    // Where a second step lands when the first starts from the beginning:
    // about three minutes, the length past which a dictation starts reading
    // as a text.
    private const int SecondStepChars = 2000;

    private const double ProfileColumnWidth = 120;

    private bool _loading;

    // The length field of each step card, in step order. A committed length moves its neighbours' bounds in
    // place: rebuilding the cards would pull the field out from under the
    // pointer between two clicks on its arrows.
    private readonly List<NumberBox> _lengthBoxes = new();

    // Set while code writes a length field, so its ValueChanged is not taken
    // for the person's edit.
    private bool _syncingLengths;

    // The "in blocks of" field of each step card: shown while the steps
    // rewrite as the person speaks, hidden and kept otherwise (Page 6).
    private readonly List<FrameworkElement> _blockFields = new();

    // The fold's header as its x:Uid gives it, "Rewrite while I speak": put
    // back when transcription streams again.
    private readonly object _whileSpeakingHeader;

    // The fold's rows. Its Items list tells the fold nothing when it changes,
    // so a removed or added step would not show: the rows go through an
    // ItemsSource that does, starting from the two rows the XAML declares.
    private readonly ObservableCollection<object> _rows;

    public LlmDictationSection()
    {
        InitializeComponent();
        _whileSpeakingHeader = StepsExpander.Header;
        _rows = new ObservableCollection<object>(StepsExpander.Items);
        StepsExpander.ItemsSource = _rows;
    }

    private static LlmSettings Settings => LlmSettingsService.Instance.Current;
    private static DictationRewriteSettings Dictation => Settings.Dictation;

    // Page 3: without streaming transcription nothing is transcribed before
    // Stop, so "Rewrite while I speak" is hidden and every step rewrites at
    // Stop.
    private static bool TranscriptionStreams => LlmSettingsModule.TranscriptionStreams?.Invoke() ?? true;

    // Whether the steps rewrite as the person speaks on this machine: the
    // switch, where it applies.
    private static bool RewritesWhileSpeaking => TranscriptionStreams && Dictation.RewriteWhileSpeaking;

    public void Reload()
    {
        _loading = true;
        EnableToggle.IsOn = Dictation.Enabled;
        WhileSpeakingToggle.IsOn = Dictation.RewriteWhileSpeaking;
        _loading = false;
        RebuildSteps();
    }

    // Page 7: the switch moves no length; it shows or hides the block sizes
    // and redraws the timeline in the other mode.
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

        // Taken by the first profile no step names yet (else the first
        // profile, or none while no profile exists), with the block size of
        // the step before it: the fields and the list move it from there.
        List<RewriteStep> steps = Dictation.Steps;
        string profileId = (Settings.Profiles.FirstOrDefault(p => !steps.Any(step => step.ProfileId == p.Id))
            ?? Settings.Profiles.FirstOrDefault())?.Id ?? "";
        steps.Insert(index, new RewriteStep { ProfileId = profileId, FromChars = chars, BlockChars = steps[index - 1].BlockChars });
        LlmSettingsService.Instance.Save();
        RebuildSteps();
    }

    // Where a new step lands, as its place in the list and its length. After
    // the last one, at twice its start (SecondStepChars after a first step
    // from the beginning): doubling keeps the steps growing apart as
    // dictations lengthen. Once the last one is at the maximum, halfway
    // through the widest gap between two steps, so "Add a step" still adds
    // one. Null only when no length is left between any two steps.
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

    // The fold's rows: the timeline first, then the steps, then "Add a step".
    private void RebuildSteps()
    {
        _rows.Clear();
        _lengthBoxes.Clear();
        _blockFields.Clear();
        _rows.Add(TimelineRow);
        List<RewriteStep> steps = Dictation.Steps;
        for (int i = 0; i < steps.Count; i++)
            _rows.Add(BuildStepCard(i));
        _rows.Add(AddStepRow);

        UpdateLengthBounds();
        ApplyState();
    }

    private void ApplyState()
    {
        StepsExpander.Visibility = Dictation.Enabled ? Visibility.Visible : Visibility.Collapsed;
        // Page 3: without streaming transcription the switch does not apply
        // and is hidden; the fold stays, named for the steps it holds.
        WhileSpeakingToggle.Visibility = TranscriptionStreams ? Visibility.Visible : Visibility.Collapsed;
        StepsExpander.Header = TranscriptionStreams ? _whileSpeakingHeader : Loc.GetFrom(Module, "LlmTimeline_Name");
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

    // Each field stops one grain short of its neighbours, so the steps stay
    // strictly increasing whatever is typed. A step's bounds always hold its
    // own value, so moving them never changes it. The arrows step by the grain
    // of the current length, so they move finely on a short length and
    // coarsely on a long one.
    private void UpdateLengthBounds()
    {
        List<RewriteStep> steps = Dictation.Steps;
        _syncingLengths = true;
        try
        {
            for (int i = 0; i < _lengthBoxes.Count && i < steps.Count; i++)
            {
                NumberBox box = _lengthBoxes[i];
                // The first step goes down to 0, from the beginning.
                box.Minimum = i > 0 ? DictationRewriteSettings.Above(steps[i - 1].FromChars) : 0;
                box.Maximum = i + 1 < steps.Count
                    ? Math.Max(box.Minimum, DictationRewriteSettings.Below(steps[i + 1].FromChars))
                    : DictationRewriteSettings.MaxChars;
                SetGrain(box, steps[i].FromChars);
            }
        }
        finally { _syncingLengths = false; }
    }

    // [Profile ▾]   From [1000] characters   in blocks of [600]   [🗑]
    private SettingsCard BuildStepCard(int index)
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
        length.Children.Add(Caption(Loc.GetFrom(Module, "LlmStep_From")));
        length.Children.Add(BuildLengthBox(step));
        length.Children.Add(Caption(Loc.GetFrom(Module, "LlmStep_Characters")));

        // Page 6: the size of the stretch this step's profile rewrites in one
        // go, shown only while the steps rewrite as the person speaks.
        var blocks = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            VerticalAlignment = VerticalAlignment.Center,
            Visibility = RewritesWhileSpeaking ? Visibility.Visible : Visibility.Collapsed,
        };
        blocks.Children.Add(Caption(Loc.GetFrom(Module, "LlmStep_InBlocksOf")));
        // The unit is the length's, just before it, as the mockup reads:
        // a second "characters" would push the card past its width.
        blocks.Children.Add(BuildBlockBox(step));
        _blockFields.Add(blocks);

        // A step alone cannot be removed: its row keeps the room of the
        // button, laid out but not shown, so its fields stay on the same
        // edges as when a second step comes.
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
        // The fields sit where a card's header goes and the remove button
        // where its content goes, against the right edge: the row of a fold
        // is indented, and the button stays in view however narrow it is.
        // The profile takes a fixed width and the other columns size to
        // their content, the same on every row, so the columns line up.
        var fields = new Grid { ColumnSpacing = 12 };
        fields.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(ProfileColumnWidth) });
        fields.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        fields.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Place(fields, profileCombo, 0);
        profileCombo.HorizontalAlignment = HorizontalAlignment.Stretch;
        Place(fields, length, 1);
        Place(fields, blocks, 2);

        return new SettingsCard
        {
            Header = fields,
            Content = remove,
        };

        static void Place(Grid grid, FrameworkElement element, int column)
        {
            Grid.SetColumn(element, column);
            grid.Children.Add(element);
        }
    }

    private NumberBox BuildLengthBox(RewriteStep step)
    {
        NumberBox lengthBox = NewNumberBox(step.FromChars);
        AutomationProperties.SetName(lengthBox, Loc.GetFrom(Module, "LlmStep_LengthName"));
        _lengthBoxes.Add(lengthBox);

        // ValueChanged on a NumberBox is the commit (Enter, focus loss, an
        // arrow click), the end of the gesture, so it writes at once.
        lengthBox.ValueChanged += (_, _) =>
        {
            if (_syncingLengths) return;
            // A cleared field gives NaN: the stored length comes back rather
            // than an empty field. A typed figure is kept on the grain and
            // between the neighbours, here rather than trusting the control.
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
            LlmSettingsService.Instance.Save();
            UpdateLengthBounds();
            ApplyState();
        };
        return lengthBox;
    }

    // The block size: on the grain of its size, within the block bounds, and
    // written at the commit of the field, like a length.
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
        // Arrows on hover and focus, in a flyout that pushes no layout.
        SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Compact,
        ValidationMode = NumberBoxValidationMode.InvalidInputOverwritten,
        MinWidth = 96,
        VerticalAlignment = VerticalAlignment.Center,
        // Digits only, no grouping, as every number field of the app.
        NumberFormatter = new Windows.Globalization.NumberFormatting.DecimalFormatter
        {
            IntegerDigits = 1,
            FractionDigits = 0,
            IsGrouped = false,
        },
    };

    // The arrows step by the grain of the current value, finely on a short
    // one and coarsely on a long one.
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

    // Scope: the steps, back to one first step from the beginning; the
    // profiles stay, and so does "Rewrite dictations", the person's choice
    // rather than a value to tune (the rule LlmResetDefaults keeps for the
    // module switch). No confirmation: the steps come back in a few clicks.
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
