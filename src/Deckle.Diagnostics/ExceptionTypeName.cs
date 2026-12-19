namespace Deckle.Diagnostics;

public static class ExceptionTypeName
{
    public static string Of(Exception? exception, string none = "") => exception is null ? none : exception.GetType().Name;
}
