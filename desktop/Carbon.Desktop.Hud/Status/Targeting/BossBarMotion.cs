// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Ui.Menu;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Status.Targeting;

/// <summary>
/// How the boss bar moves: it drops in from above while its health fills from nothing, flashes white and eases to the new
/// colour when the phase changes, and fades out. Frame-stepped, with no allocations.
/// </summary>
internal sealed class BossBarMotion
{
    public const float SlideInPixels = 16f;
    public const float EnterSeconds = 0.22f;
    public const float FillSeconds = 0.6f;
    public const float FlashSeconds = 0.08f;
    public const float ColorSeconds = 0.4f;
    public const float LeaveSeconds = 0.13f;

    /// <summary>How much of the white flash is left with ReduceFlashes.</summary>
    public const float ReducedFlash = 0.35f;

    private bool _shown;
    private ulong _boss;
    private int _phase;
    private float _age;
    private float _leaving = LeaveSeconds;
    private float _sincePhase = FlashSeconds + ColorSeconds;
    private ColorRgba _from;
    private bool _reduceMotion;
    private bool _reduceFlashes;

    /// <summary>Gets whether anything of the bar still shows.</summary>
    public bool IsVisible => _shown || _leaving < LeaveSeconds;

    /// <summary>Gets how opaque the bar is, 0 to 1.</summary>
    public float Opacity => _shown
        ? Math.Clamp(_age / (EnterSeconds * 0.6f), 0f, 1f)
        : 1f - UiMotion.EaseInCubic(_leaving / LeaveSeconds);

    /// <summary>Gets how far above its place the bar is, in whole pixels; 0 with ReduceMotion.</summary>
    public float OffsetY => !_shown || _reduceMotion ? 0f : MathF.Round(-SlideInPixels * (1f - UiMotion.EaseOutBack(_age / EnterSeconds)));

    /// <summary>Gets the share of the health shown while the bar fills; 1 with ReduceMotion.</summary>
    public float FillScale => _reduceMotion || !_shown ? 1f : UiMotion.EaseOutCubic(_age / FillSeconds);

    /// <summary>Gets the health fill's colour now.</summary>
    public ColorRgba Color
    {
        get
        {
            ColorRgba to = BossHealthBarWidget.PhaseColor(_phase);
            if (_sincePhase >= FlashSeconds + ColorSeconds)
            {
                return to;
            }

            ColorRgba flash = MenuPalette.MixRounded(_from, new ColorRgba(255, 255, 255, 255), _reduceFlashes ? ReducedFlash : 1f);
            return _sincePhase < FlashSeconds
                ? flash
                : MenuPalette.MixRounded(flash, to, UiMotion.EaseOutCubic((_sincePhase - FlashSeconds) / ColorSeconds));
        }
    }

    /// <summary>Takes this frame: whether boss <paramref name="boss"/> shows, and in which phase.</summary>
    public void Step(float dt, bool shown, ulong boss, int phase, bool reduceMotion, bool reduceFlashes)
    {
        _reduceMotion = reduceMotion;
        _reduceFlashes = reduceFlashes;
        if (!shown)
        {
            _leaving = _shown ? 0f : MathF.Min(LeaveSeconds, _leaving + dt);
            _shown = false;
            return;
        }

        if (!_shown || boss != _boss)
        {
            _shown = true;
            _boss = boss;
            _phase = phase;
            _age = 0f;
            _sincePhase = FlashSeconds + ColorSeconds;
            return;
        }

        _age += dt;
        _sincePhase += dt;
        if (phase != _phase)
        {
            _from = BossHealthBarWidget.PhaseColor(_phase);
            _phase = phase;
            _sincePhase = 0f;
        }
    }
}
