using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;

namespace Deckle.Mail.Hub;

public sealed partial class TaskColumn : UserControl
{
    private DateOnly _today;
    private DateOnly? _proposed;
    private Flyout? _calendarFlyout;

    public TaskColumn() => InitializeComponent();

    public event Action<DateOnly?>? DayChosen;

    public event Action? UndoRequested;

    public Func<bool>? AcceptsClick { get; set; }

    public Button UndoTarget => UndoButton;

    public Button AddTaskTarget => AddTaskButton;

    public bool IsEmpty
        => AddTaskButton.Visibility == Visibility.Collapsed && DonePanel.Visibility == Visibility.Collapsed;

    public void ShowAddTask(DateOnly? proposed, DateOnly today, string accessibleSentence)
    {
        _today = today;
        _proposed = proposed;
        AddTaskText.Text = MailText.AddTask(proposed, today);
        AutomationProperties.SetName(AddTaskButton, MailText.Format("Task_AddName_Format", AddTaskText.Text, accessibleSentence));
        _menu = BuildMenu();
        AddTaskButton.Visibility = Visibility.Visible;
        DonePanel.Visibility = Visibility.Collapsed;
    }

    public void ShowEmpty()
    {
        AddTaskButton.Visibility = Visibility.Collapsed;
        DonePanel.Visibility = Visibility.Collapsed;
    }

    public void ShowResult(string result, bool waitsForMailbox, string? waitingFor)
    {
        ShowDone(canUndo: true);
        ResultText.Text = result;
        ResultText.Visibility = Visibility.Visible;
        ReasonLabel.Visibility = Visibility.Collapsed;
        PendingDot.Visibility = waitsForMailbox ? Visibility.Visible : Visibility.Collapsed;
        if (waitsForMailbox && waitingFor is not null)
        {
            string name = MailText.Format("Task_WaitsFor_Format", waitingFor);
            ToolTipService.SetToolTip(PendingDot, name);
            AutomationProperties.SetName(PendingDot, name);
        }
    }

    public void ShowReason(string reason)
    {
        ShowDone(canUndo: true);
        ResultText.Visibility = Visibility.Collapsed;
        ReasonLabel.Text = reason;
        ReasonLabel.Visibility = Visibility.Visible;
        PendingDot.Visibility = Visibility.Collapsed;
    }

    public void ShowUndone(string words)
    {
        ShowDone(canUndo: false);
        ResultText.Text = words;
        ResultText.Visibility = Visibility.Visible;
        ReasonLabel.Visibility = Visibility.Collapsed;
        PendingDot.Visibility = Visibility.Collapsed;
    }

    public void SetUndoName(string accessibleName) => AutomationProperties.SetName(UndoButton, accessibleName);

    public void OpenMenu(bool constrainToWindow = false)
    {
        if (_menu is null) return;
        // WinUI refuses the change once the menu has opened: set it only when asked, before the first opening.
        if (constrainToWindow && !_menu.ShouldConstrainToRootBounds)
            MailWindow.TryConstrain(() => _menu.ShouldConstrainToRootBounds = true);
        _menu.ShowAt(AddTaskButton);
    }

    private MenuFlyout? _menu;

    private void OnAddTaskClick(object sender, RoutedEventArgs e)
    {
        if (AcceptsClick?.Invoke() == false) return;
        OpenMenu();
    }

    private void ShowDone(bool canUndo)
    {
        AddTaskButton.Visibility = Visibility.Collapsed;
        DonePanel.Visibility = Visibility.Visible;
        UndoButton.Visibility = canUndo ? Visibility.Visible : Visibility.Collapsed;
        UndoPlaceholder.Visibility = canUndo ? Visibility.Collapsed : Visibility.Visible;
    }

    private void OnUndoClick(object sender, RoutedEventArgs e) => UndoRequested?.Invoke();

    private MenuFlyout BuildMenu()
    {
        var menu = ComponentMotion.Still(new MenuFlyout { Placement = FlyoutPlacementMode.BottomEdgeAlignedLeft });
        MenuFlyoutItem? selected = null;

        foreach (TaskDayChoice choice in TaskDays.Menu(_proposed, _today))
        {
            if (choice.Kind == TaskDayChoiceKind.NoDay)
                menu.Items.Add(new MenuFlyoutSeparator());

            var item = new MenuFlyoutItem
            {
                Text = choice.Kind switch
                {
                    TaskDayChoiceKind.Proposed => MailText.NoBreak(MailDates.Day(choice.Day!.Value, _today)),
                    TaskDayChoiceKind.Today => MailText.Get("Menu_Today"),
                    TaskDayChoiceKind.Tomorrow => MailText.Get("Menu_Tomorrow"),
                    TaskDayChoiceKind.PickADay => MailText.Get("Menu_PickADay"),
                    _ => MailText.Get("Menu_NoDay"),
                },
                KeyboardAcceleratorTextOverride = choice.Kind switch
                {
                    TaskDayChoiceKind.Proposed => MailText.Get("Menu_FromTheMail"),
                    TaskDayChoiceKind.Today or TaskDayChoiceKind.Tomorrow => MailDates.Day(choice.Day!.Value, _today),
                    _ => "",
                },
            };
            TaskDayChoice chosen = choice;
            item.Click += (_, _) => OnChoice(chosen);
            menu.Items.Add(item);
            if (choice.IsSelected) selected ??= item;

            if (choice.Kind == TaskDayChoiceKind.Proposed)
                menu.Items.Add(new MenuFlyoutSeparator());
        }

        // Set focus as Programmatic: Windows then draws its focus rectangle only when the menu was opened from the keyboard.
        if (selected is not null)
            menu.Opened += (_, _) => selected.Focus(FocusState.Programmatic);
        return menu;
    }

    private void OnChoice(TaskDayChoice choice)
    {
        switch (choice.Kind)
        {
            case TaskDayChoiceKind.PickADay:
                ShowCalendar();
                break;
            case TaskDayChoiceKind.NoDay:
                DayChosen?.Invoke(null);
                break;
            default:
                DayChosen?.Invoke(choice.Day);
                break;
        }
    }

    public void OpenCalendar(bool constrainToWindow = false)
    {
        ShowCalendar();
        if (constrainToWindow && _calendarFlyout is { ShouldConstrainToRootBounds: false } flyout)
        {
            flyout.Hide();
            MailWindow.TryConstrain(() => flyout.ShouldConstrainToRootBounds = true);
            flyout.ShowAt(AddTaskButton);
        }
    }

    private void ShowCalendar()
    {
        var calendar = new CalendarView
        {
            SelectionMode = CalendarViewSelectionMode.Single,
            MinDate = new DateTimeOffset(_today.ToDateTime(TimeOnly.MinValue)),
            FirstDayOfWeek = Windows.Globalization.DayOfWeek.Monday,
            BorderThickness = new Thickness(0),
            Background = new Microsoft.UI.Xaml.Media.SolidColorBrush(Microsoft.UI.Colors.Transparent),
        };
        calendar.SetDisplayDate(new DateTimeOffset((_proposed ?? _today).ToDateTime(TimeOnly.MinValue)));
        calendar.SelectedDatesChanged += (sender, args) =>
        {
            if (args.AddedDates.Count == 0) return;
            _calendarFlyout?.Hide();
            DayChosen?.Invoke(DateOnly.FromDateTime(args.AddedDates[0].DateTime));
        };
        var presenter = new Style(typeof(FlyoutPresenter))
        {
            BasedOn = Application.Current.Resources["DefaultFlyoutPresenterStyle"] as Style,
        };
        presenter.Setters.Add(new Setter(PaddingProperty, new Thickness(0)));
        _calendarFlyout = ComponentMotion.Still(new Flyout
        {
            Content = calendar,
            Placement = FlyoutPlacementMode.BottomEdgeAlignedLeft,
            FlyoutPresenterStyle = presenter,
        });
        _calendarFlyout.ShowAt(AddTaskButton);
    }
}
