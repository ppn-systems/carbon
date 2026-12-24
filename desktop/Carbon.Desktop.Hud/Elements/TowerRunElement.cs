// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Hud.Tower;
using Carbon.Graphics.Batching.Sprites;

using System;
using System.Numerics;
using Carbon.Contracts.Items;
namespace Carbon.Desktop.Hud.Elements;

/// <summary>The challenge tower run display at the top centre (ADR-095).</summary>
public sealed class TowerRunElement : HudElementView
{
    private readonly HudSurface _surface;

    internal TowerRunElement(HudSurface surface) => _surface = surface;

    private readonly TowerRunWidget _widget = new();

    internal override HudElement Element => HudElement.TowerRun;

    internal override void DrawSkin(SpriteBatch spriteBatch, in HudFrame f)
    {
        TowerView run = f.World.Tower;
        TowerRunWidget.DrawSkin(spriteBatch, f.Skin, in run, f.ViewportWidth, f.BackgroundMouse, _surface.State.PointerDown);
    }

    internal override void DrawText(SpriteBatch spriteBatch, in HudFrame f)
    {
        TowerView run = f.World.Tower;
        _widget.DrawText(spriteBatch, f.Fonts.Ui, in run, f.ViewportWidth);
    }

    /// <summary>Handles a click on the run display's Leave button; returns <see langword="true"/> when it took the click.</summary>
    public bool HandleTowerRunClick(IWorldReadModel world, IGameplayController controller, Vector2 mousePos, int viewportWidth)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(controller);
        (mousePos, viewportWidth) = _surface.ToCanvas(mousePos, viewportWidth);
        if (!_surface.State.IsVisible || _surface.State.HasActiveModal || !world.Tower.IsRunning || !TowerRunWidget.LeaveButton(viewportWidth).Contains(mousePos))
        {
            return false;
        }

        _ = controller.TrySendTowerCommand(TowerAction.Leave, 0UL, 0);
        return true;
    }
}
