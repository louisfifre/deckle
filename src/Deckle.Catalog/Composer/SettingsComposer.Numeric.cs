using System;
using CommunityToolkit.WinUI.Controls;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Deckle.Localization;

namespace Deckle.Catalog;

public sealed partial class SettingsComposer
{
    private void BuildMagnitude(SettingsCard card, SettingDescriptor s)
    {
        var args = (MagnitudeArgs)s.Args!;

        double step = MagnitudeGrain.StepFor(args.Minimum, args.Maximum, args.Integer);
        int decimals = MagnitudeGrain.DecimalsFor(step);

        var box = new NumberBox
        {
            Minimum = args.Minimum,
            Maximum = args.Maximum,
            SmallChange = step,
            LargeChange = step * 5,
            SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Compact,
            MinWidth = 96,
            VerticalAlignment = VerticalAlignment.Center,
        };

        var decimalFormatter = MagnitudeGrain.FieldFormatter(decimals);
        string autoWord = Loc.Get("SettingsComposer_ValueAuto");
        box.NumberFormatter = args.Auto is double auto
            ? new SentinelNumberFormatter(decimalFormatter, auto, autoWord)
            : decimalFormatter;
        box.Value = AsDouble(s.GetValue());

        Slider? slider = args.Slider
            ? new Slider
            {
                Minimum = args.Minimum,
                Maximum = args.Maximum,
                StepFrequency = step,
                Width = 180,
                IsThumbToolTipEnabled = false,
                VerticalAlignment = VerticalAlignment.Center,
                Value = AsDouble(s.GetValue()),
            }
            : null;

        bool coordinating = false;

        if (slider is not null)
        {
            var hold = new GestureHold();
            slider.AddHandler(UIElement.PointerPressedEvent,
                new PointerEventHandler((_, _) => hold.Begin()), handledEventsToo: true);
            var endGesture = new PointerEventHandler((_, _) =>
            {
                if (hold.End() is double held) Write(s, held);
            });
            slider.AddHandler(UIElement.PointerReleasedEvent, endGesture, handledEventsToo: true);
            slider.AddHandler(UIElement.PointerCaptureLostEvent, endGesture, handledEventsToo: true);
            slider.AddHandler(UIElement.PointerCanceledEvent, endGesture, handledEventsToo: true);

            slider.ValueChanged += (_, e) =>
            {
                if (coordinating) return;
                double snapped = MagnitudeGrain.Snap(e.NewValue, decimals);
                coordinating = true;
                try { if (box.Value != snapped) box.Value = snapped; }
                finally { coordinating = false; }
                args.Preview?.Invoke(snapped);
                if (_syncingFromModel) return;
                if (hold.Offer(snapped)) Write(s, snapped);
            };
        }

        box.ValueChanged += (_, _) =>
        {
            if (coordinating) return;
            if (double.IsNaN(box.Value)) return;
            double snapped = MagnitudeGrain.Snap(box.Value, decimals);
            coordinating = true;
            try
            {
                if (box.Value != snapped) box.Value = snapped;
                if (slider is not null && slider.Value != snapped) slider.Value = snapped;
            }
            finally { coordinating = false; }
            args.Preview?.Invoke(snapped);
            if (_syncingFromModel) return;
            Write(s, snapped);
        };

        var content = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 12,
            VerticalAlignment = VerticalAlignment.Center,
        };
        if (slider is not null) content.Children.Add(slider);
        content.Children.Add(box);

        if (!string.IsNullOrEmpty(args.Unit))
            card.Header = Loc.Format("SettingsComposer_HeaderWithUnit", ResolveHeader(s.LabelKey), args.Unit);

        (FrameworkElement cardContent, Action? updateReset) = WrapWithReset(card, content, s,
            () => AsDouble(s.Default!()) is var d && d == args.Auto
                ? autoWord
                : DefaultValueText.Magnitude(d, decimals, args.Unit));
        card.Content = cardContent;

        _refreshers.Add(() =>
        {
            double value = AsDouble(s.GetValue());
            coordinating = true;
            try
            {
                if (slider is not null && slider.Value != value) slider.Value = value;
                if (box.Value != value && !double.IsNaN(value)) box.Value = value;
            }
            finally { coordinating = false; }
            updateReset?.Invoke();
            ApplyReactiveState(card, s);
        });
    }
}
