namespace Deckle.Folders.Cli;

internal sealed class CommandFailure(string errorKey, string reasonKey, params object[] arguments)
    : Exception(Wording.Format(reasonKey, arguments))
{
    public string ErrorKey { get; } = errorKey;

    public string ReasonKey { get; } = reasonKey;

    public string Error => Wording.Get(ErrorKey);

    public string Reason => Message;
}
