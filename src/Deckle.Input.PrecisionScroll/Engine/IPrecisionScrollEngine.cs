namespace Deckle.Input.PrecisionScroll;

internal interface IPrecisionScrollEngine : IDisposable
{
    bool Start();

    void SetTuning(PrecisionScrollTuning tuning);

    event Action<string>? EndedOnItsOwn;
}
