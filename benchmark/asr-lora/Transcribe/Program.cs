// Transcribe: console harness of the ASR LoRA trial (benchmark/asr-lora).
// Purpose: transcribe a list of 16 kHz mono 16-bit WAV files with Deckle's own Parakeet runtime
// (OnnxParakeetModelLoader, LongAudioChunker, TdtGreedyDecoder, SegmentBuilder, the lexicon boost and
// recaser), for the confidence pass over training candidates and for the word error rate of the base
// and the tuned model on one held-out set.
// PRIVACY: the console shows counts and timings only, never text. The --out file holds dictation text
// and must stay under %LOCALAPPDATA%\Deckle\benchmark\asr-lora. Nothing is written to Deckle's
// telemetry, settings or logs; the settings file is only read, and only with --lexicon-from-settings.
using System.Diagnostics;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using Deckle.Transcription;
using Deckle.Transcription.Lexicon;
using Deckle.Transcription.Parakeet;
using Deckle.Transcription.Parakeet.Decoding;
using Deckle.Transcription.Parakeet.Segments;

namespace Deckle.AsrLora.Transcribe;

internal static class Program
{
    private const string Usage =
        "Transcribe --model-dir <dir> --list <jsonl> --out <jsonl> [--device dml|cpu] [--precision fp32|fp16] [--lexicon-from-settings]\n" +
        "  --list   JSON lines with at least transcription_id and audio_filepath (16 kHz mono 16-bit PCM WAV)\n" +
        "  --out    one JSON line per input; existing ids are skipped (append, resumable)\n" +
        "  --device dml (default, CPU fallback like Deckle) or cpu\n" +
        "  --lexicon-from-settings  read lexicon terms and boost switch from %LOCALAPPDATA%\\Deckle\\modules\\transcription\\settings.json (read-only; default off)\n" +
        "Console output is counts and timings only; the --out file holds dictation text.";

    private static readonly JsonSerializerOptions JsonOut = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        WriteIndented = false,
    };

    private static int Main(string[] args)
    {
        if (args.Length == 0 || args.Contains("--help") || args.Contains("-h") || args.Contains("/?"))
        {
            Console.WriteLine(Usage);
            return 0;
        }

        var opt = new Dictionary<string, string>(StringComparer.Ordinal);
        bool useLexicon = false;
        for (int i = 0; i < args.Length; i++)
        {
            if (args[i] == "--lexicon-from-settings") { useLexicon = true; continue; }
            if (!args[i].StartsWith("--", StringComparison.Ordinal) || i + 1 >= args.Length)
            {
                Console.Error.WriteLine("Bad argument. Use --help.");
                return 2;
            }
            opt[args[i]] = args[++i];
        }
        if (!opt.TryGetValue("--model-dir", out string? modelDir) || !opt.TryGetValue("--list", out string? listPath)
            || !opt.TryGetValue("--out", out string? outPath))
        {
            Console.Error.WriteLine("--model-dir, --list and --out are required. Use --help.");
            return 2;
        }
        string device = opt.GetValueOrDefault("--device", "dml").ToLowerInvariant();
        string precisionName = opt.GetValueOrDefault("--precision", "fp32").ToLowerInvariant();
        if (device is not ("dml" or "cpu") || precisionName is not ("fp32" or "fp16"))
        {
            Console.Error.WriteLine("--device is dml|cpu, --precision is fp32|fp16.");
            return 2;
        }
        var precision = precisionName == "fp16" ? ParakeetEncoderPrecision.Fp16 : ParakeetEncoderPrecision.Fp32;

        // The list: only the two fields are read, the rest of each line is ignored.
        var items = new List<(string Id, string Path)>();
        foreach (string line in File.ReadLines(listPath, Encoding.UTF8))
        {
            if (string.IsNullOrWhiteSpace(line)) continue;
            using JsonDocument doc = JsonDocument.Parse(line);
            JsonElement root = doc.RootElement;
            if (!root.TryGetProperty("transcription_id", out JsonElement id) || !root.TryGetProperty("audio_filepath", out JsonElement path))
            {
                Console.Error.WriteLine("A list line lacks transcription_id or audio_filepath.");
                return 2;
            }
            items.Add((id.GetString() ?? "", path.GetString() ?? ""));
        }

        // Resume: ids already in --out (a torn last line is ignored; it is rewritten).
        var done = new HashSet<string>(StringComparer.Ordinal);
        if (File.Exists(outPath))
        {
            foreach (string line in File.ReadLines(outPath, Encoding.UTF8))
            {
                try
                {
                    using JsonDocument doc = JsonDocument.Parse(line);
                    if (doc.RootElement.TryGetProperty("transcription_id", out JsonElement id) && id.GetString() is { } s) done.Add(s);
                }
                catch (JsonException) { }
            }
        }
        var todo = items.Where(x => !done.Contains(x.Id)).ToList();
        Console.WriteLine($"list={items.Count} already_done={items.Count - todo.Count} to_do={todo.Count}");

        string? outDir = Path.GetDirectoryName(Path.GetFullPath(outPath));
        if (!string.IsNullOrEmpty(outDir)) Directory.CreateDirectory(outDir);
        if (todo.Count == 0)
        {
            if (!File.Exists(outPath)) File.WriteAllBytes(outPath, []);
            Console.WriteLine("nothing to do");
            return 0;
        }

        // Lexicon: same source and same cleaning as Deckle (LexiconTerms.Merge), terms never printed.
        IReadOnlyList<string> terms = [];
        bool boostEnabled = false;
        if (useLexicon)
        {
            (terms, boostEnabled) = ReadLexiconSettings();
            Console.WriteLine($"lexicon_terms={terms.Count} boost={(boostEnabled && terms.Count > 0 ? "on" : "off")}");
        }

        var files = new ParakeetModelFiles(modelDir);
        var loader = new OnnxParakeetModelLoader();
        bool useGpu = device == "dml";
        var loadSw = Stopwatch.StartNew();
        ParakeetLoadedModel? model = Load(loader, files, precision, useGpu, out string loadError);
        if (model is null)
        {
            Console.Error.WriteLine($"model load failed: {loadError}");
            return 1;
        }
        Console.WriteLine($"model loaded in {loadSw.ElapsedMilliseconds} ms, device={model.Accelerator}");

        LexiconBoostTree? boost = boostEnabled && terms.Count > 0
            ? LexiconBoostTree.Build(terms, TokenTexts(model), BoostStrength)
            : null;
        var recaser = terms.Count > 0 ? new LexiconRecaser(terms) : null;

        double totalAudio = 0;
        var wall = Stopwatch.StartNew();
        int n = 0, failed = 0;
        using var writer = new StreamWriter(new FileStream(outPath, FileMode.Append, FileAccess.Write, FileShare.Read), new UTF8Encoding(false));
        foreach ((string id, string path) in todo)
        {
            n++;
            Dictionary<string, object?> row;
            double audioS = 0;
            try
            {
                float[] pcm = ReadWav(path);
                audioS = (double)pcm.Length / LongAudioChunker.SampleRate;
                var sw = Stopwatch.StartNew();
                Result r;
                try
                {
                    r = Run(model, pcm, boost, recaser);
                }
                catch (Exception) when (model.Accelerator == ParakeetAccelerators.DirectMl)
                {
                    // Deckle's own rule: a GPU that fails under load restarts the call on the CPU.
                    ParakeetLoadedModel? cpu = Load(loader, files, precision, useGpu: false, out _);
                    if (cpu is null) throw;
                    model.Dispose();
                    model = cpu;
                    boost = boostEnabled && terms.Count > 0 ? LexiconBoostTree.Build(terms, TokenTexts(model), BoostStrength) : null;
                    r = Run(model, pcm, boost, recaser);
                }
                sw.Stop();
                row = new()
                {
                    ["transcription_id"] = id,
                    ["hyp"] = r.Text,
                    ["avg_prob"] = r.AvgProb,
                    ["min_prob"] = r.MinProb,
                    ["tokens"] = r.Tokens,
                    ["audio_s"] = Math.Round(audioS, 3),
                    ["elapsed_ms"] = sw.ElapsedMilliseconds,
                    ["device"] = model.Accelerator,
                };
            }
            catch (Exception ex)
            {
                failed++;
                // The exception type only: a message could quote a path or text.
                row = new() { ["transcription_id"] = id, ["error"] = ex.GetType().Name, ["audio_s"] = Math.Round(audioS, 3), ["device"] = model.Accelerator };
            }
            totalAudio += audioS;
            writer.WriteLine(JsonSerializer.Serialize(row, JsonOut));
            writer.Flush();
            double rtf = totalAudio > 0 ? wall.Elapsed.TotalSeconds / totalAudio : 0;
            Console.WriteLine($"{n}/{todo.Count} audio_s={totalAudio:0.0} wall_s={wall.Elapsed.TotalSeconds:0.0} rtf={rtf:0.000} failed={failed}");
        }
        model.Dispose();
        return failed == 0 ? 0 : 3;
    }

    // Same constant as ParakeetBackend (private there): the boost strength in natural-log units.
    private const float BoostStrength = 2.0f;

    private sealed record Result(string Text, double AvgProb, double MinProb, List<Dictionary<string, object>> Tokens);

    // The orchestration of ParakeetBackend.Run, minus logging and cancellation: chunk, encode,
    // decode, drop control tokens, build segments, recase.
    private static Result Run(ParakeetLoadedModel model, float[] pcm, LexiconBoostTree? boost, LexiconRecaser? recaser)
    {
        var decoder = new TdtGreedyDecoder(model.Joint, model.Vocabulary.BlankId, boost: boost);
        var segments = new List<TranscriptionSegment>();
        var tokensOut = new List<Dictionary<string, object>>();
        // One encoder frame = SegmentBuilder.CentisecondsPerFrame (8) cs = 80 ms.
        double frameS = SegmentBuilder.CentisecondsPerFrame / 100.0;

        foreach (AudioChunk chunk in LongAudioChunker.Split(pcm))
        {
            var frames = model.Encoder.Encode(pcm.AsSpan(chunk.Offset, chunk.Length));
            IReadOnlyList<TdtToken> tokens = decoder.Decode(frames);
            var decoded = new List<DecodedToken>(tokens.Count);
            foreach (TdtToken t in tokens)
            {
                if (model.Vocabulary.IsSilent(t.Id)) continue;
                decoded.Add(new DecodedToken(t.Id, model.Vocabulary.TextOf(t.Id), t.Frame, t.Probability));
            }
            double offsetS = (double)chunk.Offset / LongAudioChunker.SampleRate;
            foreach (DecodedToken d in decoded)
            {
                tokensOut.Add(new Dictionary<string, object>
                {
                    ["piece"] = d.Text,
                    ["start_s"] = Math.Round(offsetS + d.Frame * frameS, 3),
                    ["prob"] = Math.Round(d.Probability, 5),
                });
            }
            long offsetCs = (long)chunk.Offset * 100 / LongAudioChunker.SampleRate;
            foreach (TranscriptionSegment built in SegmentBuilder.Build(decoded, offsetCs))
                segments.Add(recaser is null ? built : built with { Text = recaser.Apply(built.Text) });
        }

        string text = string.Join(" ", segments.Select(s => s.Text)).Trim();
        int count = segments.Sum(s => s.TextTokens);
        double avg = count > 0 ? segments.Sum(s => (double)s.Confidence * s.TextTokens) / count : 0;
        double min = segments.Count > 0 ? segments.Min(s => s.MinTokenProbability) : 0;
        return new Result(text, Math.Round(avg, 5), Math.Round(min, 5), tokensOut);
    }

    private static ParakeetLoadedModel? Load(OnnxParakeetModelLoader loader, ParakeetModelFiles files, ParakeetEncoderPrecision precision, bool useGpu, out string error)
    {
        ParakeetLoadOutcome o = loader.Load(files, precision, useGpu);
        error = o.Model is null ? $"{o.ErrorReason} {o.ExceptionType}" : "";
        return o.Model;
    }

    private static string[] TokenTexts(ParakeetLoadedModel model)
    {
        var texts = new string[model.Vocabulary.Count];
        for (int id = 0; id < texts.Length; id++) texts[id] = model.Vocabulary.TextOf(id);
        return texts;
    }

    // Read-only read of the module settings: lexicon.terms and lexicon.boostEnabled (camelCase keys).
    private static (IReadOnlyList<string> Terms, bool Boost) ReadLexiconSettings()
    {
        string path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Deckle", "modules", "transcription", "settings.json");
        using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using JsonDocument doc = JsonDocument.Parse(fs, new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
        var raw = new List<string>();
        bool boost = true; // LexiconSettings default
        foreach (JsonProperty p in doc.RootElement.EnumerateObject())
        {
            if (!p.NameEquals("lexicon") && !p.Name.Equals("lexicon", StringComparison.OrdinalIgnoreCase)) continue;
            foreach (JsonProperty q in p.Value.EnumerateObject())
            {
                if (q.Name.Equals("terms", StringComparison.OrdinalIgnoreCase) && q.Value.ValueKind == JsonValueKind.Array)
                    raw.AddRange(q.Value.EnumerateArray().Where(e => e.ValueKind == JsonValueKind.String).Select(e => e.GetString()!));
                else if (q.Name.Equals("boostEnabled", StringComparison.OrdinalIgnoreCase) && q.Value.ValueKind is JsonValueKind.True or JsonValueKind.False)
                    boost = q.Value.GetBoolean();
            }
        }
        return (LexiconTerms.Merge(raw), boost);
    }

    // 16 kHz mono 16-bit PCM WAV to float [-1, 1), the scale Deckle's capture hands the backend (s / 32768).
    private static float[] ReadWav(string path)
    {
        byte[] b = File.ReadAllBytes(path);
        if (b.Length < 12 || Encoding.ASCII.GetString(b, 0, 4) != "RIFF" || Encoding.ASCII.GetString(b, 8, 4) != "WAVE")
            throw new InvalidDataException("not_wav");
        int pos = 12, dataOff = -1, dataLen = 0;
        bool fmtOk = false;
        while (pos + 8 <= b.Length)
        {
            string tag = Encoding.ASCII.GetString(b, pos, 4);
            int len = BitConverter.ToInt32(b, pos + 4);
            int body = pos + 8;
            if (tag == "fmt ")
            {
                int format = BitConverter.ToUInt16(b, body), ch = BitConverter.ToUInt16(b, body + 2);
                int rate = BitConverter.ToInt32(b, body + 4), bits = BitConverter.ToUInt16(b, body + 14);
                fmtOk = format == 1 && ch == 1 && rate == 16000 && bits == 16;
            }
            else if (tag == "data")
            {
                dataOff = body;
                dataLen = (int)Math.Min((long)len < 0 ? long.MaxValue : len, b.Length - body);
                break;
            }
            pos = body + len + (len & 1);
        }
        if (!fmtOk) throw new InvalidDataException("not_16k_mono_pcm16");
        if (dataOff < 0) throw new InvalidDataException("no_data");
        var pcm = new float[dataLen / 2];
        for (int i = 0; i < pcm.Length; i++) pcm[i] = BitConverter.ToInt16(b, dataOff + 2 * i) / 32768f;
        return pcm;
    }
}
