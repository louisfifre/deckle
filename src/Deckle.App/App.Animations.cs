using Deckle.Diagnostics;
using Deckle.Hud;
using Deckle.Notifications;

namespace Deckle.App;

public partial class App
{
    private static void OfferOwnAnimations()
    {
        var settings = Settings.SettingsService.Instance;
        var appearance = settings.Current.Appearance;
        if (!AnimationPreference.ShouldOfferOwnAnimations(
                appearance.Animations,
                AnimationPreference.Instance.WindowsAnimationsEnabled,
                appearance.AnimationsChoiceOffered))
        {
            return;
        }

        if (NotificationDispatcher.Instance is not { } dispatcher
            || !dispatcher.CanPrompt(AnimationNotifications.OfferOwnAnimations))
        {
            return;
        }

        appearance.AnimationsChoiceOffered = true;
        settings.Save();

        _ = Task.Run(async () =>
        {
            NotificationResponse? response;
            try
            {
                response = await dispatcher.PromptAsync(AnimationNotifications.OfferOwnAnimations)
                    .ConfigureAwait(false);
            }
            catch (Exception)
            {
                return;
            }

            if (!AnimationNotifications.ShouldTurnOn(response)) return;

            settings.Current.Appearance.Animations = AnimationPreference.ModeOn;
            settings.Save();
            DeckleSettingsUxSource.Log.SettingChanged("Appearance.Animations", AnimationPreference.ModeOn);
        });
    }
}
