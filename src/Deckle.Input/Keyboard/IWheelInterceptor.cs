namespace Deckle.Input;

public interface IWheelInterceptor
{
    bool Intercept(in MouseWheelEvent wheelEvent);
}
