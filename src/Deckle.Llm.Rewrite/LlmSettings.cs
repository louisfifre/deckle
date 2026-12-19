using System;
using System.Collections.Generic;
using Deckle.Core;
using Deckle.Llm;

namespace Deckle.Llm.Rewrite;

public sealed class RewriteProfile
{
    public string Id { get; set; } = "";

    public string Name { get; set; } = "";

    public string ProviderId { get; set; } = "";

    public string Model { get; set; } = "";
    public string SystemPrompt { get; set; } = "";

    public double? Temperature { get; set; }
    public int? NumCtxK { get; set; }
    public double? TopP { get; set; }
    public double? RepeatPenalty { get; set; }

    public ReasoningLevel? Reasoning { get; set; }

    public bool HotkeyEnabled { get; set; }
    public HotkeyChord? Hotkey { get; set; }

    [System.Text.Json.Serialization.JsonIgnore]
    public bool HasActiveHotkey => HotkeyEnabled && Hotkey is { IsComplete: true };
}

public sealed class RewriteStep
{
    public string ProfileId { get; set; } = "";

    public int FromChars { get; set; }

    public int BlockChars { get; set; }
}

public sealed class DictationRewriteSettings
{
    public const int CharsPerMinute = 700;

    public const int MinChars = 100;
    public const int MaxChars = 30000;

    public const int MinBlockChars = 200;
    public const int MaxBlockChars = 12000;
    public const int DefaultBlockChars = 600;

    public bool Enabled { get; set; }

    public bool RewriteWhileSpeaking { get; set; }

    public List<RewriteStep> Steps { get; set; } = new();

    public static int GrainAt(int chars)
    {
        int target = Math.Max(chars / 20, MinChars);
        int grain = MinChars;
        for (int decade = MinChars; ; decade *= 10)
            foreach (int factor in (ReadOnlySpan<int>)[1, 2, 5])
            {
                if (decade * factor > target) return grain;
                grain = decade * factor;
            }
    }

    public static int Snap(double chars)
    {
        int clamped = (int)Math.Clamp(Math.Round(chars), 0, MaxChars);
        int grain = GrainAt(clamped);
        int rounded = (int)Math.Round(clamped / (double)grain, MidpointRounding.AwayFromZero) * grain;
        return Math.Clamp(rounded, 0, MaxChars);
    }

    public static int SnapBlock(double chars) =>
        Math.Clamp(Snap(chars), MinBlockChars, MaxBlockChars);

    public static int Above(int chars) => chars + GrainAt(chars);
    public static int Below(int chars) => chars - GrainAt(chars - 1);

    public const int CharsPerWord = 6;

    public static int ApproximateWords(int chars)
    {
        double words = chars / (double)CharsPerWord;
        int step = words < 1000 ? 10 : 100;
        return (int)Math.Round(words / step, MidpointRounding.AwayFromZero) * step;
    }
}

public sealed class LlmSettings
{
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public bool? Enabled { get; set; }

    public DictationRewriteSettings Dictation { get; set; } = new();

    public List<LlmProvider> Providers { get; set; } = new()
    {
        new() { Id = "ollama",    Name = "Ollama",    Kind = LlmProviderKind.Ollama,           Endpoint = "http://localhost:11434/api/generate" },
        new() { Id = "lm-studio", Name = "LM Studio", Kind = LlmProviderKind.OpenAiCompatible, Endpoint = "http://localhost:1234/v1" },
        new() { Id = "claude",    Name = "Claude",    Kind = LlmProviderKind.Claude },
    };

    public List<RewriteProfile> Profiles { get; set; } = new();
}
