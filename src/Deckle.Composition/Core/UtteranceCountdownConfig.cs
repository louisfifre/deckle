namespace Deckle.Composition;

public sealed record UtteranceCountdownConfig
{
    public float StartReach { get; init; } = -0.25f;
    public float EndReach { get; init; } = 1f;

    public float CourseEaseP1X { get; init; } = 0.66f;
    public float CourseEaseP1Y { get; init; } = 0f;
    public float CourseEaseP2X { get; init; } = 1f;
    public float CourseEaseP2Y { get; init; } = 0.33f;

    public double FollowSeconds { get; init; } = 0.1;
    public double RetreatSeconds { get; init; } = 0.33;
    public float RetreatEaseP1X { get; init; } = 0f;
    public float RetreatEaseP1Y { get; init; } = 0f;
    public float RetreatEaseP2X { get; init; } = 0f;
    public float RetreatEaseP2Y { get; init; } = 1f;
}
