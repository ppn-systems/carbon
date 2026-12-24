// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Hud.Rift;
using Carbon.Graphics.Batching.Sprites;

namespace Carbon.Desktop.Hud.Elements;

/// <summary>The run display of a party rift (ADR-106).</summary>
internal sealed class RiftRunElement(HudSurface surface) : HudElementView
{
    private readonly RiftRunWidget _widget = new();

    internal override HudElement Element => HudElement.RiftRun;

    internal override void DrawSkin(SpriteBatch spriteBatch, in HudFrame f)
    {
        RiftView run = f.World.Rift;
        RiftRunWidget.DrawSkin(spriteBatch, f.Skin, in run, f.ViewportWidth, f.BackgroundMouse, surface.State.PointerDown);
    }

    internal override void DrawText(SpriteBatch spriteBatch, in HudFrame f)
    {
        RiftView run = f.World.Rift;
        _widget.DrawText(spriteBatch, f.Fonts.Ui, in run, f.ViewportWidth);
    }
}
