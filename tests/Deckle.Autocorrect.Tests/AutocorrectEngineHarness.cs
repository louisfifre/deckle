using System.Text;
using Deckle.Autocorrect;
using Deckle.Input;

namespace Deckle.Autocorrect.Tests;

internal sealed class AutocorrectEngineHarness : IDisposable
{
    public readonly FakeKeyboardInputHost Host = new();
    public readonly FakeSurfaceProber Prober = new();
    public readonly SimulatedTextSurface Surface = new();
    public readonly RecordingInjector Injector;
    public readonly TypedWordTracker Tracker = new();
    public readonly ICorrectionPolicy Policy;
    public AutocorrectSettings Settings = new() { Apps = { ["notepad"] = true } };
    public readonly AutocorrectEngine Engine;

    public readonly List<CorrectionDecision> Applied = new();
    public readonly List<(string Original, string Replacement)> InjectionFailures = new();
    public readonly List<(FocusedSurface Surface, bool Enrolled)> SurfaceChanges = new();
    public readonly List<string> EnrollmentSuggestions = new();

    public double TimeMs { get; set; }

    public int DecodeCharCount { get; private set; }
    public string VisibleText => Surface.Text;

    private readonly KeyDecoder _decoder;
    private readonly Dictionary<ushort, char> _layout = new();

    public AutocorrectEngineHarness(
        ICorrectionPolicy? policy = null,
        PersonalDictionary? dictionary = null,
        IFrequencyLexicon? french = null,
        IFrequencyLexicon? english = null,
        IReadOnlyList<MistouchFamilyRecord>? mistouchFamilies = null,
        IPersonalLexicon? adopted = null)
    {
        Policy = policy ?? NeverCorrects;
        Injector = new RecordingInjector(Surface);

        _decoder = new KeyDecoder((vk, _, _, buffer) =>
        {
            DecodeCharCount++;
            buffer.Clear();
            if (_layout.TryGetValue(vk, out char ch)) { buffer.Append(ch); return 1; }
            return 0;
        });

        Engine = new AutocorrectEngine(
            Host, _decoder, Tracker, Prober, Policy, Injector,
            () => Settings, dictionary, french, english,
            mistouchFamilies: mistouchFamilies, adopted: adopted);

        Engine.SurfaceChanged += (s, e) => SurfaceChanges.Add((s, e));
        Engine.CorrectionApplied += d => Applied.Add(d);
        Engine.InjectionFailed += (o, r) => InjectionFailures.Add((o, r));
        Engine.EnrollmentSuggested += p => EnrollmentSuggestions.Add(p);
    }

    public bool Start() => Engine.Start();

    public void Type(string text) => Type(text, interKeyMs: 0);

    public void Type(string text, int interKeyMs)
    {
        foreach (char c in text)
        {
            ushort vk = VkFor(c);
            _layout[vk] = c;
            Surface.Type(c);
            RaiseDown(vk);
            if (interKeyMs > 0)
                TimeMs += interKeyMs;
        }
    }

    public void Backspace()
    {
        Surface.Backspace();
        RaiseDown(0x08);
    }
    public void Enter() { Surface.Type('\n'); RaiseDown(0x0D); }
    public void ShiftEnter()
    {
        Surface.Type('\n');
        RaiseTransition(0x10, isDown: true);
        RaiseTransition(0x0D, isDown: true);
        RaiseTransition(0x0D, isDown: false);
        RaiseTransition(0x10, isDown: false);
    }
    public void Tab() { Surface.Type('\t'); RaiseDown(0x09); }
    public void Escape() => RaiseDown(0x1B);
    public void Delete() => RaiseDown(0x2E);
    public void NavigateLeft() => RaiseDown(0x25);
    public void ControlShortcut(char c)
    {
        RaiseTransition(0x11, isDown: true);
        ushort vk = VkFor(c);
        _layout[vk] = c;
        RaiseTransition(vk, isDown: true);
        RaiseTransition(vk, isDown: false);
        RaiseTransition(0x11, isDown: false);
    }
    public void Pointer() => Host.RaisePointer();

    public void RefocusOn(FocusedSurface surface)
    {
        Prober.Surface = surface;
        Host.RaiseFocusChanged();
    }

    public void RaiseInjected(char c)
    {
        ushort vk = VkFor(c);
        _layout[vk] = c;
        Host.RaiseKey(new KeyboardKeyEvent(
            vk, ScanCode: 0, IsKeyDown: true, IsExtended: false, IsInjected: true, TimestampMs: TimeMs,
            ExtraInfo: unchecked((uint)SendInputInterop.InjectionTag.ToInt64())));
    }

    public void RaiseForeignInjected(char c)
    {
        ushort vk = VkFor(c);
        _layout[vk] = c;
        Surface.Type(c);
        Host.RaiseKey(new KeyboardKeyEvent(
            vk, ScanCode: 0, IsKeyDown: true, IsExtended: false, IsInjected: true, TimestampMs: TimeMs,
            ExtraInfo: 0x12345678));
    }

    public void ForeignReplaceSuffix(string current, string target)
    {
        if (!Surface.ReplaceSuffix(current, target))
            throw new InvalidOperationException($"The simulated surface does not end in '{current}'.");

        InjectionPlan plan = InjectionPlan.Compute(current, target);
        for (int i = 0; i < plan.Backspaces; i++)
        {
            RaiseForeignTransition(0x08, scanCode: 0, isDown: true);
            RaiseForeignTransition(0x08, scanCode: 0, isDown: false);
        }
        foreach (char unit in plan.Text)
        {
            RaiseForeignTransition(0xE7, unit, isDown: true);
            RaiseForeignTransition(0xE7, unit, isDown: false);
        }
    }

    private void RaiseForeignTransition(ushort vk, ushort scanCode, bool isDown) =>
        Host.RaiseKey(new KeyboardKeyEvent(
            vk, scanCode, isDown, IsExtended: false, IsInjected: true,
            TimestampMs: TimeMs, ExtraInfo: 0x12345678));

    private void RaiseDown(ushort vk) => RaiseTransition(vk, isDown: true);

    private void RaiseTransition(ushort vk, bool isDown) => Host.RaiseKey(new KeyboardKeyEvent(
        vk, ScanCode: 0, IsKeyDown: isDown, IsExtended: false, IsInjected: false, TimestampMs: TimeMs));

    private static ushort VkFor(char c) => c switch
    {
        ' ' => 0x20,
        >= 'a' and <= 'z' => (ushort)('A' + (c - 'a')),
        >= 'A' and <= 'Z' => (ushort)c,
        >= '0' and <= '9' => (ushort)c,
        '\'' => 0xDE,
        '-' => 0xBD,
        '.' or '…' => 0xBE,
        ',' => 0xBC,
        ';' or ':' => 0xBA,
        '?' => 0xBF,
        '!' => 0x31,
        '"' => 0xDE,
        '(' => 0x39,
        ')' => 0x30,
        _ => 0xE2,
    };

    public static FocusedSurface Editable(string process = "notepad") =>
        new(process, IsPassword: false, IsTextEditable: true);

    public static FocusedSurface PasswordBox(string process = "notepad") =>
        new(process, IsPassword: true, IsTextEditable: true);

    public static FocusedSurface ReadOnly(string process = "notepad") =>
        new(process, IsPassword: false, IsTextEditable: false);

    private static readonly ICorrectionPolicy NeverCorrects = new ScriptedPolicy((_, _) => null);

    public void Dispose() => Engine.Dispose();
}

internal sealed class FakeKeyboardInputHost : IKeyboardInputHost
{
    public event Action<KeyboardKeyEvent>? KeyReceived;
    public event Action? PointerInteraction;
    public event Action<MouseWheelEvent>? WheelObserved;
    public event Action? FocusChanged;
    public event Action? DrainRequested;

    public bool StartResult = true;
    public int StartCount;
    public int StopCount;

    public bool Start() { StartCount++; return StartResult; }
    public void Stop() => StopCount++;
    public void SetWheelInterceptor(IWheelInterceptor? interceptor) { }
    public void RequestDrain() => DrainRequested?.Invoke();
    public void RaiseKey(KeyboardKeyEvent e) => KeyReceived?.Invoke(e);
    public void RaisePointer() => PointerInteraction?.Invoke();
    public void RaiseWheel(MouseWheelEvent e) => WheelObserved?.Invoke(e);
    public void RaiseFocusChanged() => FocusChanged?.Invoke();
}

internal sealed class FakeSurfaceProber : ISurfaceProber
{
    public FocusedSurface Surface = FocusedSurface.Unknown;
    public int ProbeCount;

    public FocusedSurface Probe() { ProbeCount++; return Surface; }
}

internal sealed class RecordingInjector : ITextInjector
{
    private readonly SimulatedTextSurface? _surface;

    public RecordingInjector(SimulatedTextSurface? surface = null) => _surface = surface;

    public bool Result = true;
    public bool VerifySurfaceSuffix = true;
    public readonly List<(string Current, string Target)> Calls = new();

    public bool Replace(string current, string target)
    {
        Calls.Add((current, target));
        if (!Result)
            return false;
        if (_surface is null) return true;
        if (VerifySurfaceSuffix)
            return _surface.ReplaceSuffix(current, target);
        _surface.ApplyBlindReplacement(current, target);
        return true;
    }
}

internal sealed class ScriptedPolicy : ICorrectionPolicy
{
    private readonly Func<string, string?, CorrectionDecision?> _evaluate;
    public readonly List<(string Word, string? Previous)> Calls = new();

    public ScriptedPolicy(Func<string, string?, CorrectionDecision?> evaluate) => _evaluate = evaluate;

    public static ScriptedPolicy Maps(
        string from, string to, CorrectionReason reason = CorrectionReason.LexicalGate) =>
        new((word, _) => string.Equals(word, from, StringComparison.Ordinal)
            ? new CorrectionDecision(word, to, reason)
            : null);

    public CorrectionDecision? Evaluate(string word, IReadOnlyList<string> leftContext, CorrectionTrace? trace = null)
    {
        string? previousWord = leftContext.Count > 0 ? leftContext[^1] : null;
        Calls.Add((word, previousWord));
        return _evaluate(word, previousWord);
    }
}
