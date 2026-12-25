// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Hud.Banners;

namespace Carbon.Desktop.Hud.Elements;

/// <summary>Dark veil over the world while the player is dead (ADR-031).</summary>
internal sealed class DeathVeilElement(HudSurface surface) : HudElementView
{
    internal override HudElement Element => HudElement.DeathVeil;

    internal override void DrawGeometry(in HudFrame f) => DeathScreenWidget.DrawVeil(f.Geometry, f.ViewportWidth, f.ViewportHeight, surface.Death.VeilOpacity);
}
