// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Social.Party;
using Carbon.Graphics.Batching.Sprites;

namespace Carbon.Desktop.Hud.Elements.Bars;

/// <summary>The party frame on the left (ADR-101).</summary>
internal sealed class PartyFrameElement(HudSurface surface, IWorldCombatView combat) : HudElementView
{
    private readonly PartyFrameWidget _widget = new();

    internal override PlateKind HitPlate(Vector2 mouse, int windowWidth, int windowHeight)
    {
        (Vector2 point, _) = surface.ToCanvas(mouse, windowWidth);
        return !surface.State.IsAlone && PartyFrameWidget.Covers(surface.State.Party, surface.LeftColumn.Party, point)
            ? PlateKind.Plate
            : PlateKind.None;
    }

    internal override void DrawSkin(SpriteBatch spriteBatch, in HudFrame f)
    {
        if (!surface.State.IsAlone && surface.State.Party is { } party)
        {
            PartyFrameWidget.DrawSkin(spriteBatch, f.Skin, party, surface.LeftColumn.Party, f.BackgroundMouse);
        }
    }

    internal override void DrawText(SpriteBatch spriteBatch, in HudFrame f)
    {
        if (!surface.State.IsAlone && surface.State.Party is { } party)
        {
            _widget.DrawText(spriteBatch, f.Fonts.Ui, party, surface.LeftColumn.Party, combat.Progression?.Current);
        }
    }
}
