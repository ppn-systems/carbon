// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Hud.Pets;
using Carbon.Graphics.Batching.Sprites;

namespace Carbon.Desktop.Hud.Elements;

/// <summary>The active pet's frame at the top left (ADR-104), under the player target card while something is targeted.</summary>
internal sealed class PetFrameElement(HudSurface surface, PlayerTargetElement targets, ToastFeedWidget toasts) : HudElementView
{
    private readonly PetFrameWidget _widget = new();

    internal override HudElement Element => HudElement.PetFrame;

    private float Top => PetFrameWidget.Top(targets.BottomOrTopMargin, surface.State.IsSingleplayer ? null : surface.State.Party);

    internal override void Step(in HudStep step) => _widget.Step(step.World, toasts);

    internal override void DrawSkin(SpriteBatch spriteBatch, in HudFrame f) => PetFrameWidget.DrawSkin(spriteBatch, f.Skin, f.World.Pets, this.Top);

    internal override void DrawGeometry(in HudFrame f) => PetFrameWidget.DrawGeometry(f.Geometry, f.World, f.Art, this.Top, f.AnimTime);

    internal override void DrawText(SpriteBatch spriteBatch, in HudFrame f) => _widget.DrawText(spriteBatch, f.Fonts.Ui, f.World, this.Top);
}
