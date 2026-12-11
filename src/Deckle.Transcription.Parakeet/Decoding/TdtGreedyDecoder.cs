namespace Deckle.Transcription.Parakeet.Decoding;

internal sealed class TdtGreedyDecoder
{
    public const int DefaultMaxTokensPerStep = 10;

    private readonly ITdtJoint _joint;
    private readonly int _blankId;
    private readonly int _maxTokensPerStep;
    private readonly LexiconBoostTree? _boost;

    public TdtGreedyDecoder(ITdtJoint joint, int blankId, int maxTokensPerStep = DefaultMaxTokensPerStep, LexiconBoostTree? boost = null)
    {
        ArgumentNullException.ThrowIfNull(joint);
        ArgumentOutOfRangeException.ThrowIfNegative(blankId);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxTokensPerStep, 1);
        _joint = joint;
        _blankId = blankId;
        _maxTokensPerStep = maxTokensPerStep;
        _boost = boost;
    }

    public int BoostedTokens { get; private set; }

    public IReadOnlyList<TdtToken> Decode(IReadOnlyList<ReadOnlyMemory<float>> frames, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(frames);

        var tokens = new List<TdtToken>();
        TdtDecoderState committed = _joint.CreateInitialState();
        int lastToken = _blankId;
        int t = 0;
        int emittedAtFrame = 0;
        int boostState = LexiconBoostTree.Root;
        BoostedTokens = 0;

        while (t < frames.Count)
        {
            cancellationToken.ThrowIfCancellationRequested();

            TdtJointOutput output = _joint.Step(frames[t], lastToken, committed);
            int token = ArgMax(output.TokenLogits);
            int step = ArgMax(output.DurationLogits);

            if (token != _blankId && _boost is not null)
            {
                int boosted = BoostedArgMax(output.TokenLogits, token, boostState);
                if (boosted != token) BoostedTokens++;
                token = boosted;
                boostState = _boost.Advance(boostState, token);
            }

            if (token != _blankId)
            {
                committed = output.State;
                lastToken = token;
                tokens.Add(new TdtToken(token, t, SoftmaxProbability(output.TokenLogits, token)));
                emittedAtFrame++;
            }

            if (step > 0)
            {
                t += step;
                emittedAtFrame = 0;
            }
            else if (token == _blankId || emittedAtFrame == _maxTokensPerStep)
            {
                t++;
                emittedAtFrame = 0;
            }
        }

        return tokens;
    }

    private int BoostedArgMax(float[] logits, int modelChoice, int boostState)
    {
        int best = modelChoice;
        float bestScore = logits[modelChoice] + BonusOf(modelChoice, boostState);

        Consider(_boost!.From(boostState));
        if (boostState != LexiconBoostTree.Root) Consider(_boost.From(LexiconBoostTree.Root));
        return best;

        void Consider(ReadOnlySpan<LexiconBoostTree.Transition> steps)
        {
            foreach (LexiconBoostTree.Transition s in steps)
            {
                if (s.Token == _blankId || (uint)s.Token >= (uint)logits.Length) continue;
                float score = logits[s.Token] + BonusOf(s.Token, boostState);
                if (score > bestScore)
                {
                    bestScore = score;
                    best = s.Token;
                }
            }
        }
    }

    private float BonusOf(int token, int boostState)
    {
        float bonus = _boost!.BonusOf(boostState, token);
        return boostState == LexiconBoostTree.Root ? bonus : Math.Max(bonus, _boost.BonusOf(LexiconBoostTree.Root, token));
    }

    private static int ArgMax(float[] values)
    {
        if (values.Length == 0) throw new ArgumentException("A logits vector cannot be empty.", nameof(values));
        int best = 0;
        for (int i = 1; i < values.Length; i++)
        {
            if (values[i] > values[best]) best = i;
        }
        return best;
    }

    private static float SoftmaxProbability(float[] logits, int index)
    {
        float max = logits[ArgMax(logits)];
        double sum = 0;
        foreach (float v in logits) sum += Math.Exp(v - max);
        return (float)(Math.Exp(logits[index] - max) / sum);
    }
}
