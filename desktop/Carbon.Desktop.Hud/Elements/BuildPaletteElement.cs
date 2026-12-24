// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Hud.Build;
using Carbon.Graphics.Batching.Sprites;

namespace Carbon.Desktop.Hud.Elements;

/// <summary>Architect Build Palette bar above the hotbar (<c>[B]</c>, ADR-046).</summary>
internal sealed class BuildPaletteElement(HudSurface surface, BuildPaletteWidget palette) : HudElementView
{
    internal override HudElement Element => HudElement.BuildPalette;

    internal override void DrawSkin(SpriteBatch spriteBatch, in HudFrame f)
    {
        if (surface.State.IsBuildPaletteShown)
        {
            palette.DrawSkin(spriteBatch, f.Skin, f.World, f.World, surface.State.BuildPalette, f.ViewportWidth, f.ViewportHeight, f.BackgroundMouse);
        }
    }

    internal override void DrawGeometry(in HudFrame f)
    {
        if (surface.State.IsBuildPaletteShown)
        {
            palette.DrawGeometry(f.Geometry, f.World, f.World, f.Art, surface.State.BuildPalette, f.ViewportWidth, f.ViewportHeight);
        }
    }

    internal override void DrawText(SpriteBatch spriteBatch, in HudFrame f)
    {
        if (surface.State.IsBuildPaletteShown)
        {
            palette.DrawText(spriteBatch, f.Fonts.Ui, f.World, f.World, surface.State.BuildPalette, f.ViewportWidth, f.ViewportHeight);
        }
    }
}
