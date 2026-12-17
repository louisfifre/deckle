using System.Threading.Channels;
using Deckle.Diagnostics;

namespace Deckle.Transcription;

internal sealed class TakeAudioRecorder
{
    internal const int BlockSamples = 16_000;

    private static readonly TimeSpan DrainTimeout = TimeSpan.FromSeconds(5);

    private readonly TakeAudioRecoveryStore _store;
    private readonly Channel<float[]> _blocks = Channel.CreateUnbounded<float[]>(
        new UnboundedChannelOptions { SingleReader = true, SingleWriter = true });
    private readonly Task _writer;
    private readonly object _gate = new();

    private float[] _block = new float[BlockSamples];
    private int _filled;
    private long _samples;
    private bool _completed;

    private TakeAudioRecorder(TakeAudioRecoveryStore store)
    {
        _store = store;
        _writer = Task.Run(WriteAsync);
    }

    public static TakeAudioRecorder? Start(TakeAudioRecoveryStore store)
        => store.TryBegin() ? new TakeAudioRecorder(store) : null;

    public void Push(ReadOnlyMemory<float> samples)
    {
        lock (_gate)
        {
            if (_completed) return;

            ReadOnlySpan<float> remaining = samples.Span;
            _samples += remaining.Length;
            while (!remaining.IsEmpty)
            {
                int take = Math.Min(remaining.Length, BlockSamples - _filled);
                remaining[..take].CopyTo(_block.AsSpan(_filled));
                _filled += take;
                remaining = remaining[take..];

                if (_filled == BlockSamples)
                {
                    _blocks.Writer.TryWrite(_block);
                    _block = new float[BlockSamples];
                    _filled = 0;
                }
            }
        }
    }

    public double Complete()
    {
        long samples;
        lock (_gate)
        {
            if (!_completed)
            {
                _completed = true;
                if (_filled > 0)
                {
                    _blocks.Writer.TryWrite(_block.AsSpan(0, _filled).ToArray());
                    _filled = 0;
                }
                _blocks.Writer.Complete();
            }
            samples = _samples;
        }

        try { _writer.Wait(DrainTimeout); }
        catch (AggregateException ex)
        {
            DeckleWhispSource.Log.TeardownExceptionIgnored(
                "take_audio_writer", ExceptionTypeName.Of(ex.InnerException ?? ex), ex.Message);
        }
        _store.Close();
        return samples / (double)TakeAudioRecoveryStore.SampleRate;
    }

    private async Task WriteAsync()
    {
        await foreach (float[] block in _blocks.Reader.ReadAllAsync().ConfigureAwait(false))
            _store.TryAppend(block);
    }
}
