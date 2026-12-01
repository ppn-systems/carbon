// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Desktop.Rendering.Hud;

/// <summary>
/// Open/close progress of the full-screen HUD modals: opens over 0.16 s (ease-out-cubic) and closes over 0.12 s
/// (ease-in-cubic). Pure frame-stepped math with no allocations and no GL calls. <see cref="HudUiState"/> owns one.
/// </summary>
public sealed class ModalTransition
{
    private const float OpenSeconds = 0.16f;
    private const float CloseSeconds = 0.12f;
    private const float ClosedScale = 0.92f;

    /// <summary>Gets the openness in <c>[0, 1]</c>: 0 is hidden, 1 is fully open.</summary>
    public float Progress { get; private set; }

    /// <summary>Gets whether the most recent step was an opening step (otherwise closing).</summary>
    public bool IsOpening { get; private set; }

    /// <summary>Gets whether anything is still drawn (the modal is open or still animating out).</summary>
    public bool IsVisible => this.Progress > 0f;

    /// <summary>Gets the eased opacity: ease-out while opening, ease-in while closing.</summary>
    public float Alpha => this.IsOpening ? EaseOutCubic(this.Progress) : EaseInCubic(this.Progress);

    /// <summary>Gets the panel scale: 0.92 when fully hidden, 1.0 when fully open.</summary>
    public float Scale => ClosedScale + ((1f - ClosedScale) * this.Alpha);

    /// <summary>Advances the transition by <paramref name="frameDt"/> seconds towards open or closed.</summary>
    /// <param name="wantOpen">Whether a modal should be shown this frame.</param>
    /// <param name="frameDt">Frame seconds; negative values are treated as zero.</param>
    public void Step(bool wantOpen, float frameDt)
    {
        float dt = MathF.Max(0f, frameDt);
        if (wantOpen != this.IsOpening)
        {
            // Reversing mid-animation: re-derive Progress so the new curve starts at the current alpha, not a jump.
            float alpha = this.Alpha;
            this.Progress = wantOpen ? 1f - MathF.Cbrt(1f - alpha) : MathF.Cbrt(alpha);
        }

        this.IsOpening = wantOpen;
        this.Progress = wantOpen
            ? MathF.Min(1f, this.Progress + (dt / OpenSeconds))
            : MathF.Max(0f, this.Progress - (dt / CloseSeconds));
    }

    /// <summary>Scales a backdrop's base alpha by a fade factor, clamped to <c>[0, 1]</c>.</summary>
    /// <param name="baseAlpha">The backdrop's full-strength alpha.</param>
    /// <param name="fade">The fade factor, usually <see cref="Alpha"/>.</param>
    /// <returns>The alpha to draw with.</returns>
    public static byte ScaleAlpha(byte baseAlpha, float fade) => (byte)MathF.Round(baseAlpha * Math.Clamp(fade, 0f, 1f));

    private static float EaseOutCubic(float t)
    {
        float inv = 1f - t;
        return 1f - (inv * inv * inv);
    }

    private static float EaseInCubic(float t) => t * t * t;
}
