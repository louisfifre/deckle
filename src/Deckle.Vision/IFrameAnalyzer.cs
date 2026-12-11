namespace Deckle.Vision;

public interface IFrameAnalyzer
{
    FrameAnalysisHint Analyze(SampledFrame frame);
}
