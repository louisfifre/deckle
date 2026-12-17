using System.Numerics;
using Deckle.Diagnostics;
using Microsoft.UI.Composition;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;
using Deckle.Composition;

namespace Deckle.Hud;

public sealed partial class HudChrono
{
    private readonly HudComposition.DigitRevealVisual?[] _reveals
        = new HudComposition.DigitRevealVisual?[DigitCount];

    private HudComposition.RevealConeMaterial? _revealMaterial;

    private FrameworkElement[]? _cellElements;

    private bool _revealsFailed;
    private int  _revealBuildAttempts;

    private bool _revealBuildEnded;

    private bool _revealIncidentOpen;

    private const int MaxRevealBuildAttempts = 90;

    private const int RevealIncidentAttempts = 10;

    private bool RevealsPending()
    {
        for (int i = 0; i < _reveals.Length; i++)
            if (_reveals[i] is null) return true;
        return false;
    }

    private void EnsureReveals()
    {
        if (_revealsFailed) return;
        if (_digitPrimary is null || _cellElements is null) return;
        if (_processingStroke is null) return;

        float hostW = (float)ProcessingSurfaceHost.ActualWidth;
        float hostH = (float)ProcessingSurfaceHost.ActualHeight;
        if (hostW <= 0f || hostH <= 0f) { hostW = 272f; hostH = 78f; }
        var hostSize = new Vector2(hostW, hostH);
        var cfg  = _processingStroke.Config;
        var apex = new Vector2(
            cfg.CloneCentreXFraction * hostW,
            cfg.CloneCentreYFraction * hostH);

        var compositor = ElementCompositionPreview
            .GetElementVisual(ProcessingSurfaceHost).Compositor;

        try
        {
            _revealMaterial ??= HudComposition.BuildRevealConeMaterial(
                compositor, hostSize, apex, cfg, _animationsEnabled);

            for (int i = 0; i < DigitCount; i++)
            {
                if (_reveals[i] is not null) continue;

                var cell = _cellElements[i];
                float cw = (float)cell.ActualWidth;
                float ch = (float)cell.ActualHeight;
                if (cw <= 0f || ch <= 0f) continue;

                CompositionBrush glyphAlphaMask = _digitPrimary[i].GetAlphaMask();

                Point o = cell.TransformToVisual(ProcessingSurfaceHost)
                              .TransformPoint(new Point(0, 0));
                var conicCentre = apex - new Vector2((float)o.X, (float)o.Y);

                var reveal = HudComposition.CreateDigitReveal(
                    compositor,
                    _processingStroke,
                    _revealMaterial,
                    glyphAlphaMask,
                    new Vector2(cw, ch),
                    conicCentre);

                ElementCompositionPreview.SetElementChildVisual(cell, reveal.Visual);
                _reveals[i] = reveal;

                DeckleHudSource.Log.RevealGeometry(cw, ch, o.X, o.Y, hostW, hostH);
            }

            if (!RevealsPending()) NoteRevealsBuilt();
        }
        catch (System.Exception ex)
        {
            TearDownReveals();
            NoteRevealBuildFailure(ex);
        }
    }

    private void NoteRevealBuildFailure(System.Exception ex)
    {
        _revealBuildAttempts++;
        string exType = ExceptionTypeName.Of(ex);
        DeckleHudSource.Log.RevealBuildAttemptFailed(_revealBuildAttempts, exType, ex.Message);

        if (!_revealIncidentOpen && _revealBuildAttempts >= RevealIncidentAttempts)
        {
            _revealIncidentOpen = true;
            DeckleHudSource.Log.RevealMaskDegraded(_revealBuildAttempts, exType, ex.Message);
        }

        if (_revealBuildAttempts >= MaxRevealBuildAttempts)
        {
            _revealsFailed = true;
            if (!_revealBuildEnded)
            {
                _revealBuildEnded = true;
                DeckleHudSource.Log.RevealBuildEnded("latched", _revealBuildAttempts);
            }
        }
    }

    private void NoteRevealsBuilt()
    {
        if (_revealBuildEnded) return;
        _revealBuildEnded = true;
        DeckleHudSource.Log.RevealBuildEnded("built", _revealBuildAttempts);

        if (_revealIncidentOpen)
        {
            _revealIncidentOpen = false;
            DeckleHudSource.Log.RevealMaskRecovered(_revealBuildAttempts);
        }
    }

    private void TearDownReveals()
    {
        for (int i = 0; i < _reveals.Length; i++)
        {
            if (_reveals[i] is null) continue;
            if (_cellElements is not null)
                ElementCompositionPreview.SetElementChildVisual(_cellElements[i], null);
            _reveals[i]!.Dispose();
            _reveals[i] = null;
        }
        _revealMaterial?.Dispose();
        _revealMaterial = null;
    }
}
