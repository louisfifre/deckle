namespace Deckle.Input;

public readonly record struct TouchpadContact(int Id, int X, int Y, bool Tip, bool Confidence);
