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
    // The curve block: the one CurveEditor hosted vertically in the card, full
    // width, with the Default-gated trailing reset shared with Path and Editor.
    // The editor writes through the descriptor's setter when a gesture ends (a
    // handle's release, a field's commit, a key nudge), never per tick, so the
    // gesture rule holds here as for a slider. The frame and the sentence are
    // re-read on every refresh, so the plot follows the anchors that set its
    // bounds and the description says what the current points do.
    //
    // The anchors (CurveArgs.Anchors) are the frame's values as fields in the
    // editor's legend: the doctrine's curve exception puts a curve's values in
    // fields beside the drawing, which is also how a screen reader edits them.
    // An anchor with a Role is also moved in the drawing, by the endpoint handle
    // of the frame coordinate it stands for, and written at the handle's release.
    // Each writes at its commit; the ones with a Default join the card's reset
    // and dirtiness, so the one wheel restores the curve and its frame.
    //
    // On an axes frame the curve is its page's instrument (2026-11-07): the plot
    // takes the card's full width and half the page's visible height, and the
    // reset ends the legend's row instead of a column beside the plot, so the
    // drawing has even margins.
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

        // A curve that describes itself carries its sentence under the plot, so
        // the card's own header and description would only repeat it above the
        // section's title (2026-11-07 review: the second header is removed). The
        // card keeps its name for a screen reader through the editor.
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
            // The legend's one grid, the one the control points take under them,
            // so both blocks share their width and their columns.
            var fields = new List<FrameworkElement>();
            foreach (CurveAnchor anchor in anchors)
            {
                fields.Add(BuildAnchorField(anchor, anchorRefreshers));
                if (anchor.Default is not null) defaultedAnchors.Add(anchor);
            }
            editor.Legend.Children.Add(CurveEditor.FieldGrid(fields));
            BindEndpoints(editor, anchors);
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

    // A legend field: the anchor's header as caption, its description as tooltip,
    // a NumberBox at the magnitude grain of its range, at the legend's one width
    // (CurveEditor.LabelledField sets it). The box writes at its
    // commit (ValueChanged on a NumberBox) and is re-read on every refresh under
    // the model-sync guard, like a Magnitude card's field.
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
            // A cleared field never persists: NaN is left for the refresh to
            // overwrite with the model's value.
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

    // The endpoint handles of the anchors that carry a Role: each axis takes
    // its anchor's bounds and its field's grain, each handle is named by its
    // anchors' captions, and a moved frame writes back every anchor it changed,
    // clamped as its field would clamp it. No anchor with a Role, no handle.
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

    // An anchor's bounds with its field's grain, the step a handle lands on.
    private static AxisLimit? Limit(CurveAnchor? anchor) => anchor is null
        ? null
        : new AxisLimit(anchor.Minimum, anchor.Maximum, MagnitudeGrain.StepFor(anchor.Minimum, anchor.Maximum, anchor.Integer));

    private static CurvePoints AsPoints(object? value)
        => value as CurvePoints ?? new CurvePoints(0.42, 0.0, 0.58, 1.0);
}
