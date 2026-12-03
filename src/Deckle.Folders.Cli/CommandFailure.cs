namespace Deckle.Folders.Cli;

// A command that could not do what it was asked. ErrorKey and ReasonKey are
// wording keys: the error says what could not be done, the reason why. The
// reason key doubles as the stable code the log records (no path, no label).
internal sealed class CommandFailure(string errorKey, string reasonKey, params object[] arguments)
    : Exception(Wording.Format(reasonKey, arguments))
{
    public string ErrorKey { get; } = errorKey;

    public string ReasonKey { get; } = reasonKey;

    public string Error => Wording.Get(ErrorKey);

    public string Reason => Message;
}
