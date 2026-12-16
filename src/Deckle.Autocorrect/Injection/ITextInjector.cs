namespace Deckle.Autocorrect;

public interface ITextInjector
{
    bool Replace(string current, string target);

    int LastWin32Error => 0;
}
