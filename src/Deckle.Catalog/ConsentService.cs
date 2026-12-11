using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Deckle.Localization;

namespace Deckle.Catalog;

public sealed record ConsentRequest(string Title, string Intro, string What, string Where, string Remind)
{
    public ContentDialogButton DefaultButton => ContentDialogButton.Close;

    public IReadOnlyList<ConsentSection> Sections { get; } = new[]
    {
        new ConsentSection(null, Intro),
        new ConsentSection("Common_Consent_WhatHeader", What),
        new ConsentSection("Common_Consent_WhereHeader", Where),
        new ConsentSection("Common_Consent_RemindHeader", Remind),
    };
}

public sealed record ConsentSection(string? HeaderKey, string Text);

public static class ConsentService
{
    public static async Task<bool> RequestAsync(XamlRoot root, ConsentRequest request)
    {
        var body = new StackPanel { Spacing = 12 };

        foreach (ConsentSection section in request.Sections)
        {
            if (section.HeaderKey is { } headerKey)
            {
                body.Children.Add(new TextBlock
                {
                    Text = Loc.Get(headerKey),
                    Style = (Style)Application.Current.Resources["BodyStrongTextBlockStyle"]
                });
            }

            body.Children.Add(new TextBlock
            {
                TextWrapping = TextWrapping.Wrap,
                Text = section.Text
            });
        }

        var dialog = new ContentDialog
        {
            Title = request.Title,
            Content = body,
            PrimaryButtonText = Loc.Get("Common_Enable"),
            CloseButtonText = Loc.Get("Common_Cancel"),
            DefaultButton = request.DefaultButton,
            XamlRoot = root
        };

        return await dialog.ShowAsync() == ContentDialogResult.Primary;
    }
}
