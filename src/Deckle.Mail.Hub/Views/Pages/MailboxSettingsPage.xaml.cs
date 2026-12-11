using Deckle.Catalog;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Navigation;
using Windows.System;

namespace Deckle.Mail.Hub;

public sealed partial class MailboxSettingsPage : Page
{
    private IMailShell? _shell;
    private TriageSession? _session;
    private string? _mailboxId;
    private bool _loading;

    public MailboxSettingsPage()
    {
        InitializeComponent();
        Header.CrumbClicked += target => _shell?.Go(target);
        Unloaded += (_, _) => PasswordField.Password = "";
    }

    private Mailbox? Mailbox => _session?.FindMailbox(_mailboxId);

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        if (e.Parameter is not MailPageArgs args) return;
        if (!ReferenceEquals(args.Shell.Session, _session))
        {
            if (_session is not null) _session.Changed -= OnSessionChanged;
            args.Shell.Session.Changed += OnSessionChanged;
        }
        _shell = args.Shell;
        _session = args.Shell.Session;
        _mailboxId = args.Destination.MailboxId;
        Build();
    }

    protected override void OnNavigatedFrom(NavigationEventArgs e)
    {
        base.OnNavigatedFrom(e);
        PasswordField.Password = "";
    }

    private void OnSessionChanged(SessionChange change)
    {
        if ((change & SessionChange.Mailboxes) != 0) Build();
    }

    private void Build()
    {
        if (Mailbox is not { } mailbox) return;
        _loading = true;
        try
        {
            string label = MailNames.Mailbox(mailbox);
            Header.SetTrail([new HeaderCrumb(MailText.Get("Nav_Settings"), MailDestination.Settings), new HeaderCrumb(label, null)]);

            NameCard.Description = MailText.Format("Mailbox_NameDescription_Format", mailbox.Address);
            if (NameBox.FocusState == FocusState.Unfocused) NameBox.Text = mailbox.GivenName ?? "";
            NameBox.PlaceholderText = mailbox.Address;

            bool connected = mailbox.Connection == MailboxConnection.Connected;
            Status.Show(connected ? ConnectionState.Connected : ConnectionState.CannotConnect);
            StatusCard.Description = connected
                ? MailText.Format("Mailbox_LastChecked_Format", MailDates.Time(mailbox.ShownAsOf))
                : MailText.Format("Problem_ShownAsOf_Format", MailDates.Time(mailbox.ShownAsOf));

            PasswordStateText.Text = MailText.Get(mailbox.HasSavedPassword ? "Mailbox_PasswordSaved" : "Mailbox_PasswordNotSaved");
            ForgetPasswordButton.Visibility = mailbox.HasSavedPassword ? Visibility.Visible : Visibility.Collapsed;
            SavePasswordButton.IsEnabled = PasswordField.Password.Length > 0;

            ServerExpander.Description = string.IsNullOrEmpty(mailbox.Server.Provider)
                ? mailbox.Server.Host
                : MailText.Format("Join_Dot_Format", mailbox.Server.Provider, mailbox.Server.Host);
            HostText.Text = mailbox.Server.Host;
            PortText.Text = mailbox.Server.Port.ToString(System.Globalization.CultureInfo.InvariantCulture);

            SortByAliasToggle.IsOn = mailbox.SortsByAlias;
            NameAliasesToggle.IsOn = mailbox.NamesAliasesFromAddress;
            AliasesExpander.IsExpanded = SortByAliasToggle.IsOn;

            foreach (object item in AliasesExpander.Items)
                if (item is UIElement element)
                    element.Visibility = SortByAliasToggle.IsOn ? Visibility.Visible : Visibility.Collapsed;
        }
        finally
        {
            _loading = false;
        }
    }

    private void OnNameKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key != VirtualKey.Enter) return;
        e.Handled = true;
        CommitName();
    }

    private void OnNameLostFocus(object sender, RoutedEventArgs e) => CommitName();

    private void CommitName()
    {
        if (_session is null || _mailboxId is null) return;
        _session.RenameMailbox(_mailboxId, NameBox.Text);
    }

    private void OnPasswordChanged(object sender, RoutedEventArgs e)
        => SavePasswordButton.IsEnabled = PasswordField.Password.Length > 0;

    private void OnSavePasswordClick(object sender, RoutedEventArgs e)
    {
        if (_session is null || _mailboxId is null) return;
        PasswordField.Password = "";
        _session.SetPasswordSaved(_mailboxId, true);
    }

    private void OnForgetPasswordClick(object sender, RoutedEventArgs e)
    {
        if (_session is null || _mailboxId is null) return;
        _session.SetPasswordSaved(_mailboxId, false);
    }

    private void OnSortByAliasToggled(object sender, RoutedEventArgs e)
    {
        if (_loading || _session is null || _mailboxId is null) return;
        _session.SetSortsByAlias(_mailboxId, SortByAliasToggle.IsOn);
    }

    private void OnNameAliasesToggled(object sender, RoutedEventArgs e)
    {
        if (_loading || _session is null || _mailboxId is null) return;
        _session.SetNamesAliasesFromAddress(_mailboxId, NameAliasesToggle.IsOn);
    }

    private void OnRemoveClick(object sender, RoutedEventArgs e) => AskRemove();

    public async void AskRemove()
    {
        if (_session is null || Mailbox is not { } mailbox) return;
        int subjects = _session.WaitingCount(MailFilter.Mailbox(mailbox.Id));
        string body = subjects switch
        {
            0 => MailText.Get("Remove_Body"),
            1 => MailText.Get("Remove_BodyOneSubject"),
            int n => MailText.Format("Remove_BodySubjects_Format", n),
        };
        bool confirmed = await ConfirmationService.RequestAsync(XamlRoot, new ConfirmationRequest(
            MailText.Format("Remove_Title_Format", MailNames.Mailbox(mailbox)),
            body,
            MailText.Get("Remove_Primary"),
            IsDestructive: true));
        if (!confirmed) return;

        _session.RemoveMailbox(mailbox.Id);
        _shell?.Go(MailDestination.Settings);
    }
}
