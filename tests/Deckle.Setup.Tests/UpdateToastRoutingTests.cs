using Deckle.Notifications;
using Xunit;

namespace Deckle.Setup.Tests;

[Trait("Category", "unit")]
public sealed class UpdateToastRoutingTests
{
    [Fact]
    public void TheViewButtonOpensTheUpdateWindow()
    {
        Assert.True(SetupNotifications.ShouldOpenUpdateWindow(
            new NotificationResponse(SetupNotifications.ViewActionId, null)));
    }

    [Fact]
    public void ABodyClickOpensTheUpdateWindowAndNothingMore()
    {
        Assert.True(SetupNotifications.ShouldOpenUpdateWindow(
            new NotificationResponse(NotificationResponse.BodyActionId, null)));
    }

    [Theory]
    [InlineData("later")]
    [InlineData("install")]
    public void AnyOtherActionLeavesTheOfferParked(string actionId)
    {
        Assert.False(SetupNotifications.ShouldOpenUpdateWindow(new NotificationResponse(actionId, null)));
    }

    [Fact]
    public void ADismissedToastLeavesTheOfferParked()
    {
        Assert.False(SetupNotifications.ShouldOpenUpdateWindow(null));
    }

    [Fact]
    public void TheToastOffersViewAndLaterOnly()
    {
        Assert.Equal(
            new[] { SetupNotifications.ViewActionId, "later" },
            SetupNotifications.UpdateAvailable.Actions!.Select(a => a.Id));
    }
}
