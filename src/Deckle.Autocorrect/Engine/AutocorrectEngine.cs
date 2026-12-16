using Deckle.Autocorrect;
using Deckle.Diagnostics;
using Deckle.Input;
using System.Diagnostics.Tracing;
using System.Text;

namespace Deckle.Autocorrect;

public sealed partial class AutocorrectEngine : IDisposable
{
    private const double RollupPeriodMs = 30_000;

    private readonly IKeyboardInputHost _host;
    private readonly KeyDecoder _decoder;
    private readonly TypedWordTracker _tracker;
    private readonly ISurfaceProber _prober;
    private readonly ICorrectionPolicy _policy;
    private readonly ITextInjector _injector;
    private readonly PersonalDictionary? _dictionary;

    private readonly IPersonalLexicon? _adopted;
    private readonly Func<AutocorrectSettings> _settings;
    private readonly IFrequencyLexicon? _french;
    private readonly IFrequencyLexicon? _english;

    private readonly object _lifecycleLock = new();
    private bool _started;
    private bool _disposed;

    private readonly MistouchFamilyCorrector? _mistouch;

    private volatile FocusedSurface _surface = FocusedSurface.Unknown;

    private readonly HashSet<string> _suggested = new(StringComparer.OrdinalIgnoreCase);

    private bool _foreignMutationOpen;
    private string? _foreignMutationFallback;
    private int _foreignBackspaces;
    private StringBuilder? _foreignReplacement;

    private double _rollupStartMs = -1;
    private int _rollupCommits;
    private int _rollupCorrections;
    private int _rollupReEdited;
    private int _rollupLearning;
    private int _rollupGated;
    private bool _injectionIncidentOpen;
    private int _injectionFailures;
    private int _lastInjectionBackspaces;
    private int _lastInjectionTextLength;

    public event Action<FocusedSurface, bool>? SurfaceChanged;

    public event Action<CorrectionDecision>? CorrectionApplied;

    public event Action<string, string>? InjectionFailed;

    public event Action<string>? EnrollmentSuggested;

    public FocusedSurface CurrentSurface => _surface;

    public AutocorrectEngine(
        IKeyboardInputHost host,
        KeyDecoder decoder,
        TypedWordTracker tracker,
        ISurfaceProber prober,
        ICorrectionPolicy policy,
        ITextInjector injector,
        Func<AutocorrectSettings> settings,
        PersonalDictionary? dictionary = null,
        IFrequencyLexicon? french = null,
        IFrequencyLexicon? english = null,
        IReadOnlyList<MistouchFamilyRecord>? mistouchFamilies = null,
        IPersonalLexicon? adopted = null)
    {
        _host = host;
        _decoder = decoder;
        _tracker = tracker;
        _prober = prober;
        _policy = policy;
        _injector = injector;
        _settings = settings;
        _dictionary = dictionary;
        _adopted = adopted ?? dictionary;
        _french = french;
        _english = english;
        _mistouch = mistouchFamilies is { Count: > 0 }
            ? new MistouchFamilyCorrector(mistouchFamilies, IsProtectedWord)
            : null;
    }
}
