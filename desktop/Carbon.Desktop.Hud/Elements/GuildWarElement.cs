// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Hud.GuildWars;
using Carbon.Graphics.Batching.Sprites;

namespace Carbon.Desktop.Hud.Elements;

/// <summary>The guild war panel at the top centre (ADR-097).</summary>
internal sealed class GuildWarElement(HudSurface surface) : HudElementView
{
    private readonly GuildWarWidget _widget = new();

    internal override HudElement Element => HudElement.GuildWar;

    internal override PlateKind HitPlate(IWorldReadModel world, Vector2 mouse, int windowWidth, int windowHeight)
    {
        (Vector2 point, int width) = surface.ToCanvas(mouse, windowWidth);
        return !surface.State.IsSingleplayer && surface.State.GuildWar is { } war && GuildWarWidget.Rect(width, war).Contains(point)
            ? PlateKind.Plate
            : PlateKind.None;
    }

    internal override void DrawSkin(SpriteBatch spriteBatch, in HudFrame f)
    {
        if (!surface.State.IsSingleplayer && surface.State.GuildWar is { } war)
        {
            GuildWarWidget.DrawSkin(spriteBatch, f.Skin, f.ViewportWidth, war, f.BackgroundMouse);
        }
    }

    internal override void DrawGeometry(in HudFrame f)
    {
        if (!surface.State.IsSingleplayer && surface.State.GuildWar is { } war)
        {
            GuildWarWidget.DrawGeometry(f.Geometry, f.ViewportWidth, war);
        }
    }

    internal override void DrawText(SpriteBatch spriteBatch, in HudFrame f)
    {
        if (!surface.State.IsSingleplayer && surface.State.GuildWar is { } war)
        {
            _widget.DrawText(spriteBatch, f.Fonts.Ui, f.ViewportWidth, f.ViewportHeight, war, surface.State.FrameTime);
        }
    }
}
