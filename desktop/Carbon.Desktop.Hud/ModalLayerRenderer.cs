// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Hud.Windows;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud;

/// <summary>
/// The modal pass of the HUD: draws the open (or closing) window over its scrim, moved and veiled as
/// <see cref="ModalTransition"/> says.
/// </summary>
internal sealed class ModalLayerRenderer(HudUiState state, HudWindowRegistry windows)
{
    /// <summary>Draws the window of <paramref name="frame"/> if one is open or still leaving.</summary>
    /// <param name="frame">The frame's inputs; its <c>ScreenProj</c> and <c>TransitionAlpha</c> are filled in here.</param>
    public void Render(in HudWindowFrame frame)
    {
        ModalTransition transition = state.ModalTransition;
        if ((!state.HasActiveModal && !transition.IsVisible) || windows[state.DisplayedModalKind] is not HudWindow window)
        {
            return;
        }

        // The window moves in whole screen pixels; the scrim stays where it is and only fades.
        float scale = frame.Skin.PixelScale;
        float offset = MathF.Round(transition.Offset * scale) / scale;
        Matrix4x4 panel = Matrix4x4.CreateTranslation(0f, offset, 0f) * frame.BackdropProj;
        frame.Skin.Requests.Footprint.Reset();
        window.Render(frame with { ScreenProj = panel, TransitionAlpha = transition.Alpha });
        this.DrawVeil(in frame, in panel, transition.Veil);
    }

    private void DrawVeil(in HudWindowFrame frame, in Matrix4x4 panel, float veil)
    {
        RectangleF area = frame.Skin.Requests.Footprint.Area;
        if (veil <= 0f || area.Width <= 0f)
        {
            return;
        }

        ColorRgba color = UiPalette.GlassWindow with { A = (byte)MathF.Round(255f * Math.Min(1f, veil)) };
        frame.Geometry.Begin(panel);
        frame.Geometry.FillRectangle(in area, color);
        frame.Geometry.End();
    }
}
