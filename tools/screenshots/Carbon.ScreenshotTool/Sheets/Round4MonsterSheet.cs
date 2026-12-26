// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Graphics.Batching;
using System.Numerics;

namespace Carbon.ScreenshotTool.Sheets;

/// <summary><c>monsters_showcase_round4.bmp</c>: the round 4 monsters in the same bands.</summary>
internal sealed class Round4MonsterSheet : IShowcaseSheet
{
    public void Draw(SheetSurface surface)
    {
        surface.Clear(new Vector4(0.03f, 0.12f, 0.18f, 1.0f));
        surface.Geometry.Begin(surface.Screen);
        MonsterBands.Draw(surface, MonsterLineups.Round4Upper, MonsterLineups.Round4Lower);
        surface.Geometry.End();
        surface.Sprites.Begin(DepthSortMode.Immediate, transformMatrix: surface.Screen);
        surface.Label("ROUND 4 MONSTERS - IDLE AND ATTACK", new Vector2(28f, 20f), SheetColours.Gold, 1.4f);
        MonsterBands.Names(surface, MonsterLineups.Round4Upper, MonsterLineups.Round4Lower);
        surface.Sprites.End();
        surface.Save("monsters_showcase_round4.bmp");
    }
}
