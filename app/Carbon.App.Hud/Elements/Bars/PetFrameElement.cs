// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.App.Abstractions.World.Activities;
using Carbon.App.Abstractions.World.Ports;
using Carbon.App.Hud.Activities.Pets;
using Carbon.Graphics.Batching.Sprites;

namespace Carbon.App.Hud.Elements.Bars;

/// <summary>The active pet's frame at the top left (ADR-104), at the foot of the left column.</summary>
internal sealed class PetFrameElement(HudSurface surface, IWorldTerrainView terrain, IWorldCombatView combat, IPetSession pets) : ElementView
{
    private readonly PetFrameWidget _widget = new();

    private float Top => surface.LeftColumn.PetTop;

    internal override void DrawSkin(SpriteBatch spriteBatch, in ElementFrame f) => PetFrameWidget.DrawSkin(spriteBatch, f.Skin, pets.View, this.Top);

    internal override void DrawGeometry(in ElementFrame f) => PetFrameWidget.DrawGeometry(f.Geometry, terrain, pets, f.Art, this.Top, f.AnimTime);

    internal override void DrawText(SpriteBatch spriteBatch, in ElementFrame f) => _widget.DrawText(spriteBatch, f.Fonts.Ui, combat, pets,
        this.Top);
}
