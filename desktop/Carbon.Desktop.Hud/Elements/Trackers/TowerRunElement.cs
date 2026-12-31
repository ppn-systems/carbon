// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Diagnostics;
using System.Numerics;
using Carbon.Desktop.Abstractions.World.Activities.Runs;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Hud.Activities.Rift;
using Carbon.Desktop.Hud.Activities.Tower;
using Carbon.Graphics.Batching.Sprites;

namespace Carbon.Desktop.Hud.Elements.Trackers;

/// <summary>The challenge tower run display at the top centre (ADR-095).</summary>
public sealed class TowerRunElement : HudElementView
{
    private readonly HudSurface _surface;
    private readonly IWorldTerrainView _terrain;
    private readonly IWorldEconomyView _economy;

    internal TowerRunElement(HudSurface surface, IWorldTerrainView terrain, IWorldEconomyView economy)
    {
        _surface = surface;
        _terrain = terrain;
        _economy = economy;
    }

    private readonly TowerRunWidget _widget = new();
    private readonly LeaveConfirm _leave = new();

    internal override void DrawSkin(SpriteBatch spriteBatch, in HudFrame f)
    {
        TowerView run = RunCardFold.IsFolded(_terrain) ? default : _economy.Tower.View;
        TowerRunWidget.DrawSkin(spriteBatch, f.Skin, in run, f.ViewportWidth, f.BackgroundMouse, _surface.State.PointerDown, _surface.TopStack.Instance);
    }

    internal override void DrawText(SpriteBatch spriteBatch, in HudFrame f)
    {
        TowerView run = RunCardFold.IsFolded(_terrain) ? default : _economy.Tower.View;
        _widget.DrawText(spriteBatch, f.Fonts.Ui, in run, f.ViewportWidth, _leave.IsAsking(Stopwatch.GetElapsedTime(0).TotalSeconds), _surface.TopStack.Instance);
    }

    internal override PlateKind HitPlate(Vector2 mouse, int windowWidth, int windowHeight)
    {
        TowerView run = _economy.Tower.View;
        (Vector2 point, int width) = _surface.ToCanvas(mouse, windowWidth);
        return run.IsRunning && !RunCardFold.IsFolded(_terrain) && TowerRunWidget.Panel(width, _surface.TopStack.Instance).Contains(point)
            ? PlateKind.Plate
            : PlateKind.None;
    }

    /// <summary>Handles a click on the run display's Leave button; returns <see langword="true"/> when it took the click.</summary>
    public bool HandleTowerRunClick(IWorldTerrainView terrain, ITowerSession tower, Vector2 mousePos, int viewportWidth)
    {
        ArgumentNullException.ThrowIfNull(terrain);
        ArgumentNullException.ThrowIfNull(tower);
        (mousePos, viewportWidth) = _surface.ToCanvas(mousePos, viewportWidth);
        if (!_surface.State.IsVisible || _surface.State.Windows.HasOpen || !tower.View.IsRunning || RunCardFold.IsFolded(terrain) || !TowerRunWidget.LeaveButton(viewportWidth, _surface.TopStack.Instance).Contains(mousePos))
        {
            return false;
        }

        if (_leave.Press(Stopwatch.GetElapsedTime(0).TotalSeconds))
        {
            _ = tower.TryLeave();
        }

        return true;
    }
}
