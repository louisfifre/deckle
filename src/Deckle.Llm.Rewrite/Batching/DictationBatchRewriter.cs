using System.Diagnostics;
using System.Linq;
using Deckle.Diagnostics;
using Deckle.Llm;

namespace Deckle.Llm.Rewrite;

public sealed class DictationBatchRewriter
{
    readonly IRewriteService _service;
    readonly DictationBatcher _batcher;
    readonly DictationDocument _document = new();
    readonly object _gate = new();

    readonly List<Request> _requests = new();
    readonly Dictionary<DictationDocument.Block, Request> _latest = new();

    RewriteProfile? _profile;
    int _blockChars;
    int _generation;

    Task? _cacheWriter;

    int _flushedChars;

    public DictationBatchRewriter(IRewriteService service, int blockChars)
    {
        _service = service;
        _batcher = new DictationBatcher(blockChars);
        _blockChars = blockChars;
    }

    public DictationDocument Document => _document;

    public RewriteProfile? Profile
    {
        get { lock (_gate) return _profile; }
    }

    public int BatchCount => _document.BlockCount;

    public event Action? BatchReturned;

    public void Push(string text, bool startsParagraph)
    {
        lock (_gate)
        {
            DictationBatch? batch = _batcher.Push(text, startsParagraph);
            if (batch is not null) Close(batch, flushed: false);
            _document.SetOpen(_batcher.OpenText, _batcher.OpenStartsParagraph);
        }
    }

    public void Use(RewriteProfile profile, int? blockChars = null)
    {
        lock (_gate)
        {
            int size = blockChars ?? _blockChars;
            if (_profile is not null && _profile.Id == profile.Id && size == _blockChars) return;

            _profile = profile;
            _blockChars = size;
            _batcher.ThresholdChars = size;
            _generation++;
            _cacheWriter = null;

            DictationDocument.Block[] cut = _document.Regroup(size);
            DeckleLlmSource.Log.BatchRewriteProfileChanged();
            DeckleLlmSource.Log.BatchRewriteProfileChangedDetail(_generation, profile.Name, cut.Length, size);
            foreach (DictationDocument.Block block in cut) Send(block, SendReason.Resent);
        }
    }

    public void Complete()
    {
        lock (_gate)
        {
            DictationBatch? batch = _batcher.Flush();
            _flushedChars = batch?.Text.Length ?? 0;
            if (batch is not null) Close(batch, flushed: true);
            _document.SetOpen("", false);
        }
    }

    public string Snapshot() => _document.Snapshot();

    public DictationBatchResult Assemble()
    {
        Complete();

        Request[] latest;
        int generation;
        Request[] waited;
        int queued, resent, tailChars;
        lock (_gate)
        {
            latest = _document.Blocks()
                .Select(block => _latest.GetValueOrDefault(block))
                .OfType<Request>()
                .ToArray();
            generation = _generation;

            waited = latest.Where(r => !r.Task.IsCompleted).ToArray();
            queued = waited.Count(r => r.BehindCacheWriter && !r.Started);
            resent = waited.Count(r => r.Reason == SendReason.Resent);
            tailChars = _flushedChars;
        }

        foreach (Request request in latest)
        {
            try
            {
                request.Task.GetAwaiter().GetResult();
            }
            catch (Exception ex)
            {
                DeckleLlmSource.Log.BatchRewriteFellBack(
                    request.Block.Index, "task_faulted", ExceptionTypeName.Of(ex), ex.Message);
            }
        }

        long waitLoadMs = 0;
        foreach (Request request in waited)
            if (request.Outcome is { } waitedOutcome) waitLoadMs += waitedOutcome.Result.LoadMs;

        Request[] all;
        lock (_gate) all = _requests.ToArray();

        long llmMs = 0, loadMs = 0, promptEvalMs = 0, evalMs = 0;
        int promptTokens = 0, evalTokens = 0, cacheWriteTokens = 0, cacheReadTokens = 0;
        foreach (Request request in all)
        {
            if (request.Outcome is not { } outcome) continue;
            llmMs        += outcome.ElapsedMs;
            loadMs       += outcome.Result.LoadMs;
            promptEvalMs += outcome.Result.PromptEvalMs;
            evalMs       += outcome.Result.EvalMs;
            promptTokens += outcome.Result.PromptTokens;
            evalTokens   += outcome.Result.EvalTokens;
            cacheWriteTokens += outcome.Result.CacheWriteTokens;
            cacheReadTokens  += outcome.Result.CacheReadTokens;
        }

        int[] shown = _document.Generations();
        int fallbacks = shown.Count(g => g == 0 || g < generation);

        return new DictationBatchResult(
            _document.Snapshot(), shown.Length, fallbacks,
            llmMs, loadMs, promptEvalMs, evalMs, promptTokens, evalTokens,
            cacheWriteTokens, cacheReadTokens,
            waited.Length, queued, resent, waitLoadMs, tailChars);
    }

    void Close(DictationBatch batch, bool flushed)
    {
        DictationDocument.Block block = _document.Add(batch.Text, batch.StartsParagraph);
        if (_profile is not null) Send(block, flushed ? SendReason.Flushed : SendReason.Closed);
    }

    enum SendReason { Closed, Flushed, Resent }

    void Send(DictationDocument.Block block, SendReason reason)
    {
        bool flushed = reason == SendReason.Flushed;
        bool cached = !(flushed && _document.BlockCount == 1);
        var request = new Request(block, _generation, _profile!, reason);
        _requests.Add(request);
        _latest[block] = request;

        if (!flushed && _cacheWriter is { } writer)
        {
            request.BehindCacheWriter = true;
            request.Task = writer.ContinueWith(
                _ => RewriteOne(request, cached),
                CancellationToken.None, TaskContinuationOptions.None, TaskScheduler.Default);
            return;
        }

        request.Task = Task.Run(() => RewriteOne(request, cached));
        if (cached) _cacheWriter ??= request.Task;
    }

    BatchOutcome RewriteOne(Request request, bool cached)
    {
        request.Started = true;
        DictationDocument.Block batch = request.Block;
        DeckleLlmSource.Log.BatchRewriteSentDetail(batch.Index, batch.Raw.Length, request.Profile.Name);
        var sw = Stopwatch.StartNew();
        GenerationResult result = default;
        Exception? thrown = null;
        try
        {
            result = cached
                ? _service.RewriteBatch(batch.Raw, request.Profile)
                : _service.Rewrite(batch.Raw, request.Profile);
        }
        catch (Exception ex)
        {
            thrown = ex;
        }
        sw.Stop();

        string? rewritten = string.IsNullOrWhiteSpace(result.Text) ? null : result.Text.Trim();
        if (rewritten is null)
        {
            string reason = thrown is not null ? "exception"
                          : result.Text is null ? "no_result"
                          : "blank";
            DeckleLlmSource.Log.BatchRewriteFellBack(
                batch.Index, reason, ExceptionTypeName.Of(thrown), thrown?.Message ?? "");
        }
        else
        {
            DeckleLlmSource.Log.BatchRewriteReturnedDetail(
                batch.Index, sw.ElapsedMilliseconds, batch.Raw.Length, rewritten.Length);
        }

        var outcome = new BatchOutcome(rewritten, sw.ElapsedMilliseconds, result);
        request.Outcome = outcome;

        if (_document.Apply(batch, request.Generation, rewritten))
            BatchReturned?.Invoke();
        else if (rewritten is not null)
            DeckleLlmSource.Log.BatchRewriteReadingIgnored(batch.Index, request.Generation);

        return outcome;
    }

    sealed class Request(DictationDocument.Block block, int generation, RewriteProfile profile, SendReason reason)
    {
        public SendReason Reason { get; } = reason;
        public bool BehindCacheWriter { get; set; }
        public volatile bool Started;
        public DictationDocument.Block Block { get; } = block;
        public int Generation { get; } = generation;
        public RewriteProfile Profile { get; } = profile;
        public Task<BatchOutcome> Task { get; set; } = System.Threading.Tasks.Task.FromResult(new BatchOutcome(null, 0, default));
        public BatchOutcome? Outcome
        {
            get => (BatchOutcome?)_outcome;
            set => _outcome = value;
        }
        volatile object? _outcome;
    }

    readonly record struct BatchOutcome(string? Text, long ElapsedMs, GenerationResult Result);
}
