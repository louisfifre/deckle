using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Deckle.Browser.Adblock;

public sealed class CosmeticResources
{
    public static CosmeticResources Empty { get; } = new();

    [JsonPropertyName("hide_selectors")]
    public IReadOnlyList<string> HideSelectors { get; init; } = [];

    [JsonPropertyName("injected_script")]
    public string InjectedScript { get; init; } = "";

    [JsonPropertyName("generichide")]
    public bool GenericHide { get; init; }

    [JsonPropertyName("exceptions")]
    public IReadOnlyList<string> Exceptions { get; init; } = [];
}

public sealed class AdblockEngine : IDisposable
{
    private readonly object _gate = new();
    private nint _engine;

    private AdblockEngine(nint engine) => _engine = engine;

    public static unsafe AdblockEngine Create(string rules)
    {
        ArgumentNullException.ThrowIfNull(rules);
        byte[] bytes = Encoding.UTF8.GetBytes(rules);
        nint engine;
        fixed (byte* p = bytes) engine = NativeAdblock.EngineNew(p, (nuint)bytes.Length);
        if (engine == 0) throw new InvalidOperationException("The ad blocking engine could not be built from the rules.");
        return new AdblockEngine(engine);
    }

    public static unsafe AdblockEngine Create(string rules, string trustedRules)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(trustedRules);
        byte[] bytes = Encoding.UTF8.GetBytes(rules);
        byte[] trusted = Encoding.UTF8.GetBytes(trustedRules);
        nint engine;
        fixed (byte* p = bytes) fixed (byte* t = trusted)
            engine = NativeAdblock.EngineNewTrusted(p, (nuint)bytes.Length, t, (nuint)trusted.Length);
        if (engine == 0) throw new InvalidOperationException("The ad blocking engine could not be built from the rules.");
        return new AdblockEngine(engine);
    }

    public unsafe bool UseResources(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        byte[] bytes = Encoding.UTF8.GetBytes(json);
        lock (_gate)
        {
            if (_engine == 0) return false;
            fixed (byte* p = bytes) return NativeAdblock.UseResources(_engine, p, (nuint)bytes.Length) == 1;
        }
    }

    public unsafe bool ShouldBlock(string url, string sourceUrl, string requestType)
    {
        byte[] u = Encoding.UTF8.GetBytes(url ?? "");
        byte[] s = Encoding.UTF8.GetBytes(sourceUrl ?? "");
        byte[] t = Encoding.UTF8.GetBytes(requestType ?? "");
        lock (_gate)
        {
            if (_engine == 0) return false;
            fixed (byte* up = u) fixed (byte* sp = s) fixed (byte* tp = t)
                return NativeAdblock.ShouldBlock(_engine, up, (nuint)u.Length, sp, (nuint)s.Length, tp, (nuint)t.Length) == 1;
        }
    }

    public unsafe CosmeticResources Cosmetic(string url)
    {
        byte[] u = Encoding.UTF8.GetBytes(url ?? "");
        string json;
        lock (_gate)
        {
            if (_engine == 0) return CosmeticResources.Empty;
            nuint length = 0;
            byte* result;
            fixed (byte* up = u) result = NativeAdblock.Cosmetic(_engine, up, (nuint)u.Length, &length);
            if (result == null) return CosmeticResources.Empty;
            try { json = Encoding.UTF8.GetString(result, (int)length); }
            finally { NativeAdblock.StringFree(result, length); }
        }
        try { return JsonSerializer.Deserialize<CosmeticResources>(json) ?? CosmeticResources.Empty; }
        catch (JsonException) { return CosmeticResources.Empty; }
    }

    public unsafe IReadOnlyList<string> HiddenClassIdSelectors(IEnumerable<string> classes, IEnumerable<string> ids, IEnumerable<string> exceptions)
    {
        ArgumentNullException.ThrowIfNull(classes);
        ArgumentNullException.ThrowIfNull(ids);
        ArgumentNullException.ThrowIfNull(exceptions);
        byte[] input = JsonSerializer.SerializeToUtf8Bytes(new { classes, ids, exceptions });
        string json;
        lock (_gate)
        {
            if (_engine == 0) return [];
            nuint length = 0;
            byte* result;
            fixed (byte* ip = input) result = NativeAdblock.HiddenClassIdSelectors(_engine, ip, (nuint)input.Length, &length);
            if (result == null) return [];
            try { json = Encoding.UTF8.GetString(result, (int)length); }
            finally { NativeAdblock.StringFree(result, length); }
        }
        try { return JsonSerializer.Deserialize<string[]>(json) ?? []; }
        catch (JsonException) { return []; }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (_engine == 0) return;
            NativeAdblock.EngineFree(_engine);
            _engine = 0;
        }
    }
}
