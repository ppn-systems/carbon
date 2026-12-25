// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Hud.Elements;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;

namespace Carbon.Desktop.Hud.Invitations;

/// <summary>The invitation cards above the minimap (trade, duel and party).</summary>
internal sealed class InvitationElement(HudSurface surface) : HudElementView
{
    internal override HudElement Element => HudElement.Invitations;

    /// <summary>Puts this frame's invitations into their places; call it before the column is moved down.</summary>
    public void Arrange(float frameDt)
    {
        HudUiState state = surface.State;
        InvitationFeed.Offer(state, state.FrameTime, state.Invitations);
        state.Invitations.Arrange(frameDt);
    }

    internal override PlateKind HitPlate(IWorldReadModel world, Vector2 mouse, int windowWidth, int windowHeight)
    {
        (Vector2 point, int width) = surface.ToCanvas(mouse, windowWidth);
        InvitationStack stack = surface.State.Invitations;
        for (int i = 0; i < stack.Count; i++)
        {
            if (!stack.IsLeaving(i) && InvitationLayout.Card(width, i).Contains(point))
            {
                return PlateKind.Plate;
            }
        }

        return PlateKind.None;
    }

    internal override void DrawSkin(SpriteBatch spriteBatch, in HudFrame f)
    {
        InvitationStack stack = surface.State.Invitations;
        for (int i = 0; i < stack.Count; i++)
        {
            RectangleF card = stack.DrawRect(f.ViewportWidth, i, surface.Settings.Display.ReduceMotion);
            Invitation invitation = stack[i];
            InvitationCardPainter.DrawSkin(spriteBatch, f.Skin, in card, in invitation, f.BackgroundMouse, surface.State.PointerDown, stack.Opacity(i));
        }
    }

    internal override void DrawGeometry(in HudFrame f)
    {
        InvitationStack stack = surface.State.Invitations;
        for (int i = 0; i < stack.Count; i++)
        {
            RectangleF card = stack.DrawRect(f.ViewportWidth, i, surface.Settings.Display.ReduceMotion);
            Invitation invitation = stack[i];
            InvitationCardPainter.DrawGeometry(f.Geometry, in card, in invitation, surface.State.FrameTime, stack.Opacity(i));
        }
    }

    internal override void DrawText(SpriteBatch spriteBatch, in HudFrame f)
    {
        InvitationStack stack = surface.State.Invitations;
        for (int i = 0; i < stack.Count; i++)
        {
            RectangleF card = stack.DrawRect(f.ViewportWidth, i, surface.Settings.Display.ReduceMotion);
            Invitation invitation = stack[i];
            InvitationCardPainter.DrawText(spriteBatch, f.Fonts.Ui, in card, in invitation, stack.Opacity(i));
        }

        // The tips after every card, so no card covers one.
        for (int i = 0; f.BackgroundMouse is { } mouse && i < stack.Count; i++)
        {
            RectangleF card = InvitationLayout.Card(f.ViewportWidth, i);
            Invitation invitation = stack[i];
            InvitationCardPainter.DrawTip(spriteBatch, f.Skin, f.Fonts.Ui, in card, in invitation, mouse, f.ViewportWidth, f.ViewportHeight);
        }
    }
}
