// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Graphics.Batching;
using System.Numerics;
using Carbon.Graphics.Batching.Common;

namespace Carbon.ScreenshotTool.Sheets;

/// <summary><c>monsters_showcase.bmp</c>: the core and biome monsters, idle and attacking.</summary>
internal sealed class MonsterShowcaseSheet : IShowcaseSheet
{
    public void Draw(SheetSurface surface)
    {
        surface.Clear(new Vector4(0.08f, 0.10f, 0.14f, 1.0f));
        surface.Geometry.Begin(surface.Screen);
        MonsterBands.Draw(surface, MonsterLineups.Core, MonsterLineups.Biome);
        surface.Geometry.End();

        surface.Sprites.Begin(DepthSortMode.Immediate, transformMatrix: surface.Screen);
        surface.Label("CARBON MONSTER RIGS & ATTACK ANIMATION SHOWCASE", new Vector2(28f, 20f), SheetColours.Gold, 1.4f);
        surface.Label("PER BAND - TOP: IDLE SILHOUETTE   |   BOTTOM: ARCHETYPE ATTACK + VFX", new Vector2(28f, 48f), SheetColours.White, 1.0f);
        surface.Label("BIOME SIGNATURE MONSTERS", new Vector2(28f, 386f), new ColorRgba(163, 230, 53, 255), 1.0f);
        MonsterBands.Names(surface, MonsterLineups.Core, MonsterLineups.Biome);
        surface.Sprites.End();
        surface.Save("monsters_showcase.bmp");
    }
}
