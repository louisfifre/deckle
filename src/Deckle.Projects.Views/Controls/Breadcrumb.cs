using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace Deckle.Projects.Views;

internal sealed record BreadcrumbStep(string Label, Action? Invoke);

internal sealed class Breadcrumb : UserControl
{
    private const double StepPadding = 6;

    public Breadcrumb(IReadOnlyList<BreadcrumbStep> steps, bool trailingChevron)
    {
        var row = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 2,
            Margin = new Thickness(-StepPadding, 0, 0, 0),
        };

        for (int i = 0; i < steps.Count; i++)
        {
            BreadcrumbStep step = steps[i];
            if (step.Invoke is { } invoke)
            {
                Button button = Themed.SubtleButton("TextFillColorSecondaryBrush");
                button.Content = step.Label;
                button.Padding = new Thickness(StepPadding, 2, StepPadding, 2);
                button.MinHeight = 0;
                button.Click += (_, _) => invoke();
                row.Children.Add(button);
            }
            else
            {
                TextBlock plain = Themed.Text("TextFillColorSecondaryBrush");
                plain.Text = step.Label;
                plain.VerticalAlignment = VerticalAlignment.Center;
                plain.Margin = new Thickness(StepPadding, 0, StepPadding, 0);
                row.Children.Add(plain);
            }

            if (i < steps.Count - 1 || trailingChevron) row.Children.Add(Chevron());
        }

        Content = row;
        AutomationProperties.SetName(this, string.Join(" › ", steps.Select(s => s.Label)));
    }

    private static FontIcon Chevron()
    {
        FontIcon chevron = Themed.Icon(ProjectsGlyphs.ChevronRight, 12, "TextFillColorSecondaryBrush");
        chevron.VerticalAlignment = VerticalAlignment.Center;
        return chevron;
    }

    public static Breadcrumb ForCategoryPage(ProjectsContext context) => new(
        [new BreadcrumbStep(ProjectsText.Get("Category_Breadcrumb_Projects"), () => context.Navigate(new ProjectsTarget.Home()))],
        trailingChevron: true);

    public static Breadcrumb ForProjectPage(ProjectsContext context, ProjectEntry project)
    {
        List<BreadcrumbStep> steps =
        [
            new BreadcrumbStep(ProjectsText.Get("Project_Breadcrumb_Projects"), () => context.Navigate(new ProjectsTarget.Home())),
        ];
        if (project.CategoryId is { } categoryId && context.Store.FindCategory(categoryId) is { } category)
            steps.Add(new BreadcrumbStep(category.Name, () => context.Navigate(new ProjectsTarget.Category(categoryId))));
        return new Breadcrumb(steps, trailingChevron: false);
    }
}
