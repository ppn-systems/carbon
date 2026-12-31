// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.World.Activities;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Activities.Pets;
using Carbon.Graphics.Batching.Sprites;

namespace Carbon.Desktop.Hud.Elements.Bars;

/// <summary>The active pet's frame at the top left (ADR-104), at the foot of the left column.</summary>
internal sealed class PetFrameElement(HudSurface surface, IWorldTerrainView terrain, IWorldCombatView combat, IPetSession pets) : HudElementView
{
    private readonly PetFrameWidget _widget = new();

    private float Top => surface.LeftColumn.PetTop;

    internal override void DrawSkin(SpriteBatch spriteBatch, in HudFrame f) => PetFrameWidget.DrawSkin(spriteBatch, f.Skin, pets.View, this.Top);

    internal override void DrawGeometry(in HudFrame f) => PetFrameWidget.DrawGeometry(f.Geometry, terrain, pets, f.Art, this.Top, f.AnimTime);

    internal override void DrawText(SpriteBatch spriteBatch, in HudFrame f) => _widget.DrawText(spriteBatch, f.Fonts.Ui, combat, pets,
        this.Top);
}
