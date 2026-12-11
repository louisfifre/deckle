using Windows.UI;

namespace Deckle.Vision;

public sealed record SampledFrame(
    Color Average,
    Color[] Grid,
    int Cols,
    int Rows,
    (float R, float G, float B) AverageLinear);
