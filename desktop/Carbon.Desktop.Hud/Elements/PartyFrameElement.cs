// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Hud.Party;
using Carbon.Graphics.Batching.Sprites;

namespace Carbon.Desktop.Hud.Elements;

/// <summary>The party frame on the left (ADR-101).</summary>
internal sealed class PartyFrameElement(HudSurface surface) : HudElementView
{
    private readonly PartyFrameWidget _widget = new();

    internal override HudElement Element => HudElement.Party;

    internal override PlateKind HitPlate(IWorldReadModel world, Vector2 mouse, int windowWidth, int windowHeight)
    {
        (Vector2 point, _) = surface.ToCanvas(mouse, windowWidth);
        return !surface.State.IsSingleplayer && surface.State.Party is { } party &&
            PartyFrameWidget.Rect(party, surface.LeftColumn.Party).Contains(point)
            ? PlateKind.Plate
            : PlateKind.None;
    }

    internal override void DrawSkin(SpriteBatch spriteBatch, in HudFrame f)
    {
        if (!surface.State.IsSingleplayer && surface.State.Party is { } party)
        {
            PartyFrameWidget.DrawSkin(spriteBatch, f.Skin, party, surface.LeftColumn.Party, f.BackgroundMouse);
        }
    }

    internal override void DrawText(SpriteBatch spriteBatch, in HudFrame f)
    {
        if (!surface.State.IsSingleplayer && surface.State.Party is { } party)
        {
            _widget.DrawText(spriteBatch, f.Fonts.Ui, party, surface.LeftColumn.Party, f.World.Progression?.Current);
        }
    }
}
