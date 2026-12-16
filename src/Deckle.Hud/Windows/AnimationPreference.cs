using Deckle.Settings;
using Windows.UI.ViewManagement;

namespace Deckle.Hud;

public sealed class AnimationPreference
{
    public const string ModeSystem  = "System";
    public const string ModeOn      = "On";
    public const string ModeReduced = "Reduced";

    private static readonly Lazy<AnimationPreference> _instance =
        new(() => new AnimationPreference());

    private readonly UISettings _settings = new();
    private readonly object _sync = new();
    private bool _windowsEnabled;
    private string _mode;
    private bool _animationsEnabled;

    public static AnimationPreference Instance => _instance.Value;

    private AnimationPreference()
    {
        _windowsEnabled = _settings.AnimationsEnabled;
        _mode = SettingsService.Instance.Current.Appearance.Animations;
        _animationsEnabled = Resolve(_mode, _windowsEnabled);

        if (OperatingSystem.IsWindowsVersionAtLeast(10, 0, 19041))
            _settings.AnimationsEnabledChanged += OnWindowsPreferenceChanged;

        SettingsService.Instance.Changed += OnSettingsChanged;
    }

    public bool AnimationsEnabled
    {
        get
        {
            lock (_sync) return _animationsEnabled;
        }
    }

    public bool WindowsAnimationsEnabled
    {
        get
        {
            lock (_sync) return _windowsEnabled;
        }
    }

    public event Action<bool>? Changed;

    public static bool ShouldOfferOwnAnimations(
        string? mode, bool windowsAnimationsEnabled, bool alreadyOffered)
        => !alreadyOffered
           && !windowsAnimationsEnabled
           && mode is not (ModeOn or ModeReduced);

    public static bool Resolve(string? mode, bool windowsAnimationsEnabled) => mode switch
    {
        ModeOn      => true,
        ModeReduced => false,
        _           => windowsAnimationsEnabled,
    };

    private void OnWindowsPreferenceChanged(UISettings sender, object args)
    {
        bool windows = sender.AnimationsEnabled;
        Update(() => _windowsEnabled = windows);
    }

    private void OnSettingsChanged()
    {
        string mode = SettingsService.Instance.Current.Appearance.Animations;
        Update(() => _mode = mode);
    }

    private void Update(Action write)
    {
        bool current;
        lock (_sync)
        {
            write();
            current = Resolve(_mode, _windowsEnabled);
            if (_animationsEnabled == current) return;
            _animationsEnabled = current;
        }

        Changed?.Invoke(current);
    }
}
