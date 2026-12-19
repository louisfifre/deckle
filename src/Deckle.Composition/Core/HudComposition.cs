using System.Numerics;
using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.Effects;
using Microsoft.Graphics.Canvas.Geometry;
using Microsoft.Graphics.Canvas.UI.Composition;
using Microsoft.Graphics.DirectX;
using Microsoft.UI;
using Microsoft.UI.Composition;
using Windows.UI;

namespace Deckle.Composition;

// WS_EX_LAYERED disables the DWM shell shadow, and an external DropShadow would clip into a rectangle at the HWND edge.
public static partial class HudComposition
{
    private const float  CornerRadiusDip               = 8f;

}
