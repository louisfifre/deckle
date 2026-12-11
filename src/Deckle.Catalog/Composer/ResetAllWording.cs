namespace Deckle.Catalog;

public static class ResetAllWording
{
    public static string Body(string intro, string? detail) =>
        string.IsNullOrWhiteSpace(detail) ? intro : intro + "\n\n" + detail.Trim();
}
