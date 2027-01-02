// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.App.Abstractions.World.Ports;
using Carbon.App.Hud.Activities.Bosses;
using Carbon.Graphics.Batching.Sprites;

namespace Carbon.App.Hud.Elements.Notices;

/// <summary>The scheduled world boss card in the right-hand column (ADR-102).</summary>
internal sealed class WorldBossElement(RightColumn column, IWorldTerrainView terrain) : ElementView
{
    private readonly WorldBossWidget _widget = new();

    internal override void DrawSkin(SpriteBatch spriteBatch, in ElementFrame f)
    {
        if (terrain.WorldBoss.View.IsShown)
        {
            WorldBossWidget.DrawSkin(spriteBatch, f.Skin, terrain.WorldBoss.View.Phase, f.ViewportWidth,
                column.WorldBossTop(terrain.Treasure, f.ViewportWidth));
        }
    }

    internal override void DrawText(SpriteBatch spriteBatch, in ElementFrame f)
    {
        if (terrain.WorldBoss.View is { IsShown: true } boss)
        {
            _widget.DrawText(spriteBatch, f.Font, in boss, DateTimeOffset.UtcNow, terrain.ChunkWorld.TileSize, f.ViewportWidth,
                column.WorldBossTop(terrain.Treasure, f.ViewportWidth));
        }
    }
}
