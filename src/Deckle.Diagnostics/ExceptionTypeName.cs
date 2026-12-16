namespace Deckle.Diagnostics;

public static class ExceptionTypeName
{
    public static string Of(Exception? exception) => exception?.GetType().Name ?? "";
}
