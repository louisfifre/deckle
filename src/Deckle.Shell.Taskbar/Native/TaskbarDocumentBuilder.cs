using System.Text;
using System.Text.Json;

namespace Deckle.Shell.Taskbar;

internal sealed record TaskbarRule(string Id, string Target, string Property, string Value, string? VisualState = null, bool Optional = false);

internal static class TaskbarDocumentBuilder
{
    private const string BackgroundFillTarget =
        "Taskbar.TaskbarFrame > Grid#RootGrid > Taskbar.TaskbarBackground > Grid > Rectangle#BackgroundFill";

    private const string BackgroundStrokeTarget = "Rectangle#BackgroundStroke";

    private const string NotifyIcon =
        "SystemTray.NotificationAreaIcons > ItemsPresenter > StackPanel > ContentPresenter > SystemTray.NotifyIconView#NotifyItemIcon";

    private const string QuickSettingsButton = "SystemTray.OmniButton#ControlCenterButton";
    private const string ClockButton = "SystemTray.OmniButton#NotificationCenterButton";
    private const string OmniButtonStack = " > Grid > ContentPresenter#ContentPresenter > ItemsPresenter > StackPanel";
    private const string QuickSettingsStack = QuickSettingsButton + OmniButtonStack;

    private const string SystemIconStackTail =
        " > Grid#Content > SystemTray.StackListView#IconStack > ItemsPresenter > StackPanel > ContentPresenter > SystemTray.IconView#SystemTrayIcon";

    private const string ClockStack =
        "SystemTray.DateTimeIconContent > Grid#ContainerGrid > StackPanel";

    private const string TaskButtonPanel = "Taskbar.TaskListButton > Grid#IconPanel";

    private const string ExperienceButtonPanel =
        "Taskbar.ExperienceToggleButton#LaunchListButton > Taskbar.TaskListButtonPanel#ExperienceToggleButtonRootPanel";

    public static IReadOnlyList<TaskbarRule> Rules(TaskbarCustomization customization)
    {
        var rules = new List<TaskbarRule>();

        if (customization.Background != TaskbarBackground.Native)
        {
            rules.Add(new("background.fill", BackgroundFillTarget, "Fill", "Transparent"));
            rules.Add(new("background.stroke", BackgroundStrokeTarget, "Fill", "Transparent"));
        }

        if (customization.TrayIconPitch is { } pitch)
        {
            rules.Add(new("tray.icon.minHeight", NotifyIcon, "MinHeight", Number(pitch)));
            rules.Add(new("tray.icon.minWidth", NotifyIcon, "MinWidth", "0"));
        }

        if (customization.TightenQuickSettings)
        {
            int iconPitch = customization.TrayIconPitch ?? TaskbarCustomization.DefaultCompactPitch;
            rules.Add(new("quickSettings.spacing", QuickSettingsStack, "Spacing", "0"));
            rules.Add(new("quickSettings.stack.padding", QuickSettingsStack, "Padding", "0"));
            rules.Add(new("quickSettings.button.padding", QuickSettingsButton, "Padding", "0"));
            rules.Add(new("quickSettings.icon.height", QuickSettingsStack + " > ContentPresenter > SystemTray.IconView#SystemTrayIcon", "Height", Number(iconPitch)));

            rules.Add(new("tray.mainStack.icon.minHeight", "SystemTray.Stack#MainStack" + SystemIconStackTail, "MinHeight", Number(iconPitch), Optional: true));
            rules.Add(new("tray.nonActivatableStack.icon.minHeight", "SystemTray.Stack#NonActivatableStack" + SystemIconStackTail, "MinHeight", Number(iconPitch), Optional: true));
        }

        if (customization.TaskButtonPitch is { } buttonPitch)
        {
            rules.Add(new("taskButtons.app.height", TaskButtonPanel, "Height", Number(buttonPitch)));

            double vertical = Math.Max(0, (buttonPitch - 20) / 2.0);
            rules.Add(new("taskButtons.experience.height", ExperienceButtonPanel, "Height", Number(buttonPitch)));
            rules.Add(new("taskButtons.experience.padding", ExperienceButtonPanel, "Padding", $"4,{Number(vertical)},4,{Number(vertical)}"));
        }

        if (customization.Clock is { } clock)
        {
            rules.Add(new("clock.spacing", ClockStack, "Spacing", Number(clock.LineSpacing)));
            AddClockStyle(rules, "upper", "TimeInnerTextBlock", clock.UpperStyle);
            AddClockStyle(rules, "lower", "DateInnerTextBlock", clock.LowerStyle);
        }

        if (customization.TightenClockButton)
        {
            rules.Add(new("clock.button.padding", ClockButton, "Padding", "0"));
            rules.Add(new("clock.button.stack.padding", ClockButton + OmniButtonStack, "Padding", "0,4,0,0"));
        }

        if (customization.Thumbnails is not null)
        {
            // Explorer caps a thumbnail view's width at about its 200 px box, cutting a wider thumbnail on the right.
            rules.Add(new(ThumbnailViewMaxWidthId, ThumbnailView, "MaxWidth", Number(UncappedWidth), Optional: true));
        }

        return rules;
    }

    private const string ThumbnailView = "Taskbar.TaskItemThumbnailView";
    public const string ThumbnailViewMaxWidthId = "thumbnails.view.maxWidth";

    private const double UncappedWidth = 10000;

    private static void AddClockStyle(List<TaskbarRule> rules, string block, string textBlock, ClockTextStyle style)
    {
        string target = ClockStack + " > TextBlock#" + textBlock;
        rules.Add(new($"clock.{block}.fontSize", target, "FontSize", Number(style.FontSize)));
        if (style.FontWeight is { } weight) rules.Add(new($"clock.{block}.fontWeight", target, "FontWeight", weight));
        if (style.Color is { } color) rules.Add(new($"clock.{block}.color", target, "Foreground", color));
        if (style.LineHeight is { } lineHeight)
        {
            rules.Add(new($"clock.{block}.lineHeight", target, "LineHeight", Number(lineHeight)));
            rules.Add(new($"clock.{block}.lineStacking", target, "LineStackingStrategy", "BlockLineHeight"));
        }
    }

    public static string BuildStartMenu(TaskbarCustomization customization)
    {
        using var buffer = new MemoryStream();
        using (var writer = new Utf8JsonWriter(buffer))
        {
            writer.WriteStartObject();
            WriteRules(writer, []);

            writer.WriteStartObject("behaviors");
            if (customization.StartMenu is { FullHeight: true })
            {
                writer.WriteStartObject("startMenuHeight");
                writer.WriteBoolean("enabled", true);
                writer.WriteEndObject();
            }
            if (customization.StartMenu?.Width is { } width)
            {
                writer.WriteStartObject("startMenuWidth");
                writer.WriteBoolean("enabled", true);
                writer.WriteBoolean("fill", width.IsFill);
                if (!width.IsFill) writer.WriteNumber("width", width.Value);
                writer.WriteEndObject();
            }
            writer.WriteEndObject();
            writer.WriteEndObject();
        }
        return Encoding.UTF8.GetString(buffer.ToArray());
    }

    public const string FrameSizeModule = "Taskbar.View.dll";
    public const string FrameSizeSymbol =
        "?GetFrameSize@TaskbarConfiguration@implementation@Taskbar@winrt@@SANW4TaskbarSize@Shell@UI@WindowsUdk@4@@Z";
    public const string BarThicknessId = "bar.thickness";

    public const string ThumbnailSizeModule = "Taskbar.View.dll";
    public const string ThumbnailSizeSymbol =
        "?GetScaledThumbnailSize@ThumbnailHelpers@implementation@Taskbar@winrt@@YA?AUSize@Foundation@Windows@4@U5674@M@Z";
    public const string ThumbnailBoxId = "thumbnails.size";

    public static string Build(TaskbarCustomization customization, ExplorerFunction? frameSize = null, ExplorerFunction? thumbnailSize = null)
    {
        using var buffer = new MemoryStream();
        using (var writer = new Utf8JsonWriter(buffer))
        {
            writer.WriteStartObject();
            WriteRules(writer, Rules(customization));

            if (customization.BarThickness is { } thickness && frameSize is { } function)
            {
                writer.WriteStartArray("constantReturns");
                writer.WriteStartObject();
                WriteSite(writer, BarThicknessId, function);
                writer.WriteNumber("value", thickness);
                writer.WriteEndObject();
                writer.WriteEndArray();
            }

            if (customization.Thumbnails is { } box && thumbnailSize is { } sizing)
            {
                writer.WriteStartObject("thumbnailBox");
                WriteSite(writer, ThumbnailBoxId, sizing);
                writer.WriteNumber("maxWidth", box.MaxWidth);
                writer.WriteNumber("maxHeight", box.MaxHeight);
                writer.WriteEndObject();
            }

            writer.WriteStartObject("behaviors");
            if (customization.Clock is { } clock)
            {
                writer.WriteStartObject("clock");
                writer.WriteBoolean("enabled", true);
                writer.WriteString("locale", clock.Locale);
                WriteLines(writer, "upper", clock.UpperLines);
                WriteLines(writer, "lower", clock.LowerLines);
                writer.WriteEndObject();
            }
            writer.WriteEndObject();

            writer.WriteEndObject();
        }
        return Encoding.UTF8.GetString(buffer.ToArray());
    }

    private static void WriteSite(Utf8JsonWriter writer, string id, ExplorerFunction function)
    {
        writer.WriteString("id", id);
        writer.WriteString("module", function.Module);
        writer.WriteNumber("timestamp", function.TimeDateStamp);
        writer.WriteNumber("imageSize", function.ImageSize);
        writer.WriteNumber("rva", function.Rva);
        writer.WriteString("original", Convert.ToHexString(function.Prologue));
    }

    private static void WriteRules(Utf8JsonWriter writer, IReadOnlyList<TaskbarRule> rules)
    {
        writer.WriteStartArray("rules");
        foreach (TaskbarRule rule in rules)
        {
            writer.WriteStartObject();
            writer.WriteString("id", rule.Id);
            writer.WriteString("target", rule.Target);
            writer.WriteString("property", rule.Property);
            writer.WriteString("value", rule.Value);
            if (rule.VisualState is { } state) writer.WriteString("visualState", state);
            writer.WriteEndObject();
        }
        writer.WriteEndArray();
    }

    private static void WriteLines(Utf8JsonWriter writer, string name, IReadOnlyList<ClockLine> lines)
    {
        writer.WriteStartArray(name);
        foreach (ClockLine line in lines)
        {
            writer.WriteStartObject();
            writer.WriteString(line.Kind == ClockLineKind.Date ? "date" : "time", line.Format);
            writer.WriteEndObject();
        }
        writer.WriteEndArray();
    }

    private static string Number(double value) => value.ToString(System.Globalization.CultureInfo.InvariantCulture);
}
