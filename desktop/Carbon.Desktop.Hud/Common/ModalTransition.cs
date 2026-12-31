// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Ui.Skin;

namespace Carbon.Desktop.Hud.Common;

/// <summary>
/// Open and close progress of the full-screen HUD modals (docs/art/look.md rule 8). A window never scales: it rises into
/// place while it opens, drops a little while it closes, and a veil of its own colour fades off it. With
/// <see cref="ReduceMotion"/> only the veil and the scrim fade. Pure frame-stepped math with no allocations and no GL calls.
/// <see cref="HudWindowRegistry"/> owns one.
/// </summary>
public sealed class ModalTransition
{
    private const float OpenSeconds = 0.18f;
    private const float CloseSeconds = 0.11f;
    private const float VeilSeconds = 0.14f;
    private const float OpenRise = 16f;
    private const float CloseSink = 10f;

    /// <summary>Gets or sets the ReduceMotion setting: the window stays in place.</summary>
    public bool ReduceMotion { get; set; }

    /// <summary>Gets the openness in <c>[0, 1]</c>: 0 is hidden, 1 is fully open.</summary>
    public float Progress { get; private set; }

    /// <summary>Gets whether the most recent step was an opening step (otherwise closing).</summary>
    public bool IsOpening { get; private set; }

    /// <summary>Gets whether anything is still drawn (the modal is open or still animating out).</summary>
    public bool IsVisible => this.Progress > 0f;

    /// <summary>Gets the eased opacity of the scrim: ease-out while opening, ease-in while closing.</summary>
    public float Alpha => this.IsOpening ? UiMotion.EaseOutCubic(this.Progress) : UiMotion.EaseInCubic(this.Progress);

    /// <summary>Gets how far below its place the window is drawn, in canvas units; it passes above on the way in.</summary>
    public float Offset =>
        this.ReduceMotion ? 0f
        : this.IsOpening ? OpenRise * (1f - UiMotion.EaseOutBack(this.Progress))
        : CloseSink * UiMotion.EaseInCubic(1f - this.Progress);

    /// <summary>Gets the opacity of the veil of the window colour over the window: 1 hides its contents, 0 shows them.</summary>
    public float Veil =>
        this.IsOpening ? MathF.Max(0f, 1f - (this.Progress * OpenSeconds / VeilSeconds)) : 1f - this.Progress;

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
}
