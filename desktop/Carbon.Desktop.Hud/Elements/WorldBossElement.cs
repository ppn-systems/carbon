// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Hud.Bosses;
using Carbon.Graphics.Batching.Sprites;

namespace Carbon.Desktop.Hud.Elements;

/// <summary>The scheduled world boss card in the right-hand column (ADR-102).</summary>
internal sealed class WorldBossElement(HudColumn column) : HudElementView
{
    private readonly WorldBossWidget _widget = new();

    internal override HudElement Element => HudElement.WorldBoss;

    internal override void DrawSkin(SpriteBatch spriteBatch, in HudFrame f)
    {
        if (f.World.WorldBoss.View.IsShown)
        {
            WorldBossWidget.DrawSkin(spriteBatch, f.Skin, f.World.WorldBoss.View.Phase, f.ViewportWidth, column.WorldBossTop(f.World, f.ViewportWidth));
        }
    }

    internal override void DrawText(SpriteBatch spriteBatch, in HudFrame f)
    {
        if (f.World.WorldBoss.View is { IsShown: true } boss)
        {
            _widget.DrawText(spriteBatch, f.Font, in boss, DateTimeOffset.UtcNow, f.World.ChunkWorld.TileSize, f.ViewportWidth, column.WorldBossTop(f.World, f.ViewportWidth));
        }
    }
}
