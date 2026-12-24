// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Hud.Tower;
using Carbon.Graphics.Batching.Sprites;

namespace Carbon.Desktop.Hud.Elements;

/// <summary>The challenge tower run display at the top centre (ADR-095).</summary>
internal sealed class TowerRunElement(HudSurface surface) : HudElementView
{
    private readonly TowerRunWidget _widget = new();

    internal override HudElement Element => HudElement.TowerRun;

    internal override void DrawSkin(SpriteBatch spriteBatch, in HudFrame f)
    {
        TowerView run = f.World.Tower;
        TowerRunWidget.DrawSkin(spriteBatch, f.Skin, in run, f.ViewportWidth, f.BackgroundMouse, surface.State.PointerDown);
    }

    internal override void DrawText(SpriteBatch spriteBatch, in HudFrame f)
    {
        TowerView run = f.World.Tower;
        _widget.DrawText(spriteBatch, f.Fonts.Ui, in run, f.ViewportWidth);
    }
}
