using System;
using System.Collections.Generic;
using CommunityToolkit.WinUI.Controls;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Globalization.NumberFormatting;
using Deckle.Localization;

namespace Deckle.Catalog;

public sealed partial class SettingsComposer
{
    private void BuildCurve(SettingsCard card, SettingDescriptor s)
    {
        var args = (CurveArgs)s.Args!;

        HostVertically(card);

        CurveFrame frame = args.Frame?.Invoke() ?? CurveFrame.Unit;
        var editor = new CurveEditor
        {
            AllowOutside = args.AllowOutside,
            Frame = frame,
            Floor = args.Floor?.Invoke(),
            Points = AsPoints(s.GetValue()),
        };

        if (args.Describe is not null)
        {
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(editor, ResolveHeader(s.LabelKey));
            card.Header = null!;
            card.Description = null!;
            editor.Summary = args.Describe(AsPoints(s.GetValue())) ?? ResolveDescription(s.LabelKey);
        }

        editor.PointsCommitted += (_, _) =>
        {
            if (_syncingFromModel) return;
            Write(s, editor.Points);
        };

        var anchorRefreshers = new List<Action>();
        var defaultedAnchors = new List<CurveAnchor>();
        if (args.Anchors is { Count: > 0 } anchors)
        {
            var fields = new List<FrameworkElement>();
            foreach (CurveAnchor anchor in anchors)
            {
                fields.Add(BuildAnchorField(anchor, anchorRefreshers));
                if (anchor.Default is not null) defaultedAnchors.Add(anchor);
            }
            editor.Legend.Children.Add(CurveEditor.FieldGrid(fields));
            BindEndpoints(editor, anchors);
        }

        if (args.Pause is { } pause && frame.Axes)
        {
            PauseStrip strip = BuildPauseStrip(pause);
            editor.PlotFooter = strip;
            editor.LegendAfter.Children.Add(CurveEditor.FieldGrid(
            [
                BuildAnchorField(pause.MinimumSpeech, anchorRefreshers),
                BuildAnchorField(pause.Margin, anchorRefreshers),
            ]));
            foreach (CurveAnchor value in new[] { pause.MinimumSpeech, pause.Margin })
                if (value.Default is not null) defaultedAnchors.Add(value);
            anchorRefreshers.Add(() =>
            {
                strip.MinimumSpeech = pause.MinimumSpeech.Get();
                strip.CutMargin = pause.Margin.Get();
                strip.CutAfter = pause.CutAfter();
            });
        }

        bool AnchorsDirty()
        {
            foreach (CurveAnchor anchor in defaultedAnchors)
                if (!DefaultEquals(anchor.Get(), anchor.Default!())) return true;
            return false;
        }

        void ResetAnchors()
        {
            foreach (CurveAnchor anchor in defaultedAnchors)
                anchor.Set(anchor.Default!());
        }

        (FrameworkElement content, Action? updateReset) = WrapWithTrailingReset(card, editor, s,
            extraDirty: defaultedAnchors.Count > 0 ? AnchorsDirty : null,
            extraReset: defaultedAnchors.Count > 0 ? ResetAnchors : null,
            resetHost: frame.Axes ? editor.LegendTrailing : null);
        card.Content = content;

        _refreshers.Add(() =>
        {
            foreach (Action refresh in anchorRefreshers) refresh();
            CurvePoints points = AsPoints(s.GetValue());
            if (editor.Points != points) editor.Points = points;
            editor.Frame = args.Frame?.Invoke() ?? CurveFrame.Unit;
            editor.Floor = args.Floor?.Invoke();
            if (args.Describe is not null)
                editor.Summary = args.Describe(points) ?? ResolveDescription(s.LabelKey);
            updateReset?.Invoke();
            ApplyReactiveState(card, s);
        });
    }

    private FrameworkElement BuildAnchorField(CurveAnchor anchor, List<Action> refreshers)
    {
        double step = MagnitudeGrain.StepFor(anchor.Minimum, anchor.Maximum, anchor.Integer);
        var box = new NumberBox
        {
            Minimum = anchor.Minimum,
            Maximum = anchor.Maximum,
            SmallChange = step,
            LargeChange = step * 10,
            SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Compact,
            ValidationMode = NumberBoxValidationMode.InvalidInputOverwritten,
            NumberFormatter = new DecimalFormatter
            {
                IntegerDigits = 1,
                FractionDigits = MagnitudeGrain.DecimalsFor(step),
                IsGrouped = false,
            },
            Value = anchor.Get(),
        };

        string? description = ResolveDescription(anchor.LabelKey);
        if (description is not null) ToolTipService.SetToolTip(box, description);

        box.ValueChanged += (_, e) =>
        {
            if (_syncingFromModel) return;
            if (double.IsNaN(e.NewValue)) return;
            anchor.Set(Math.Clamp(e.NewValue, anchor.Minimum, anchor.Maximum));
        };

        refreshers.Add(() =>
        {
            double value = anchor.Get();
            if (!double.IsNaN(value) && box.Value != value) box.Value = value;
        });

        return CurveEditor.LabelledField(ResolveHeader(anchor.LabelKey), box);
    }

    private void BindEndpoints(CurveEditor editor, IReadOnlyList<CurveAnchor> anchors)
    {
        CurveAnchor? Find(CurveAnchorRole role)
        {
            foreach (CurveAnchor anchor in anchors)
                if (anchor.Role == role) return anchor;
            return null;
        }

        CurveAnchor? originX = Find(CurveAnchorRole.OriginX), originY = Find(CurveAnchorRole.OriginY);
        CurveAnchor? endX = Find(CurveAnchorRole.EndX), endY = Find(CurveAnchorRole.EndY);
        var limits = new CurveEndpointLimits(Limit(originX), Limit(originY), Limit(endX), Limit(endY));
        if (!limits.OriginMovable && !limits.EndMovable) return;

        editor.EndpointLimits = limits;
        editor.OriginHandleName = Name(originX, originY);
        editor.EndHandleName = Name(endX, endY);
        editor.FrameCommitted += (_, moved) =>
        {
            if (_syncingFromModel) return;
            Write(originX, moved.OriginX);
            Write(originY, moved.OriginY);
            Write(endX, moved.EndX);
            Write(endY, moved.EndY);
        };

        string Name(CurveAnchor? x, CurveAnchor? y)
        {
            var parts = new List<string>();
            if (x is not null) parts.Add(ResolveHeader(x.LabelKey));
            if (y is not null) parts.Add(ResolveHeader(y.LabelKey));
            return string.Join(", ", parts);
        }

        static void Write(CurveAnchor? anchor, double value)
        {
            if (anchor is null) return;
            double clamped = Math.Clamp(value, anchor.Minimum, anchor.Maximum);
            if (anchor.Get() != clamped) anchor.Set(clamped);
        }
    }

    private PauseStrip BuildPauseStrip(PauseStripArgs pause)
    {
        var strip = new PauseStrip(new PauseStripText(
            Caption: ResolveHeader(pause.LabelKey),
            MinimumSpeech: ResolveEntry(pause.LabelKey, "MinimumSpeech"),
            Kept: ResolveEntry(pause.LabelKey, "Kept"),
            Dropped: ResolveEntry(pause.LabelKey, "Dropped"),
            Cut: ResolveEntry(pause.LabelKey, "Cut"),
            MinimumSpeechName: ResolveHeader(pause.MinimumSpeech.LabelKey),
            MarginName: ResolveHeader(pause.Margin.LabelKey)))
        {
            LeftInset = 24,
            RightInset = 24,
            MinimumSpeechLimit = Limit(pause.MinimumSpeech)!,
            CutMarginLimit = Limit(pause.Margin)!,
            MinimumSpeech = pause.MinimumSpeech.Get(),
            CutMargin = pause.Margin.Get(),
            CutAfter = pause.CutAfter(),
        };
        strip.MinimumSpeechCommitted += (_, value) =>
        {
            if (_syncingFromModel) return;
            pause.MinimumSpeech.Set(Math.Clamp(value, pause.MinimumSpeech.Minimum, pause.MinimumSpeech.Maximum));
        };
        strip.CutMarginCommitted += (_, value) =>
        {
            if (_syncingFromModel) return;
            pause.Margin.Set(Math.Clamp(value, pause.Margin.Minimum, pause.Margin.Maximum));
        };
        return strip;
    }

    private static AxisLimit? Limit(CurveAnchor? anchor) => anchor is null
        ? null
        : new AxisLimit(anchor.Minimum, anchor.Maximum, MagnitudeGrain.StepFor(anchor.Minimum, anchor.Maximum, anchor.Integer));

    private string ResolveEntry(string labelKey, string entry)
        => _module is null ? Loc.Get($"{labelKey}/{entry}") : Loc.GetFrom(_module, $"{labelKey}/{entry}");

    private static CurvePoints AsPoints(object? value)
        => value as CurvePoints ?? new CurvePoints(0.42, 0.0, 0.58, 1.0);
}
