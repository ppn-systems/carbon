// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Hud.Banners;
using Carbon.Graphics.Batching.Sprites;

namespace Carbon.Desktop.Hud.Elements;

/// <summary>The death screen panel: title, killer, gold lost and the Respawn button (ADR-031).</summary>
internal sealed class DeathScreenElement : HudElementView
{
    private readonly DeathScreenWidget _widget = new();

    internal override HudElement Element => HudElement.DeathScreen;

    internal override void DrawSkin(SpriteBatch spriteBatch, in HudFrame f) =>
        DeathScreenWidget.DrawSkin(spriteBatch, f.Skin, f.RespawnPending, f.ViewportWidth, f.ViewportHeight, f.BackgroundMouse, f.World.LocalPlayerDiamonds);

    internal override void DrawText(SpriteBatch spriteBatch, in HudFrame f)
    {
        if (f.Death is DeathView death)
        {
            _widget.DrawText(spriteBatch, f.Fonts.Ui, in death, f.RespawnPending, f.ViewportWidth, f.ViewportHeight, f.World.LocalPlayerDiamonds);
        }
    }
}
