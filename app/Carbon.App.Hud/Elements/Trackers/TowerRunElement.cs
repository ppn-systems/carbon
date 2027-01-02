// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Diagnostics;
using System.Numerics;
using Carbon.App.Abstractions.World.Activities.Runs;
using Carbon.App.Abstractions.World.Ports;
using Carbon.App.Abstractions.World.Views;
using Carbon.App.Hud.Activities.Rift;
using Carbon.App.Hud.Activities.Tower;
using Carbon.Contracts.Adventures.Towers;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;

namespace Carbon.App.Hud.Elements.Trackers;

/// <summary>The challenge tower run display at the top centre (ADR-225).</summary>
public sealed class TowerRunElement : ElementView
{
    private readonly HudSurface _surface;
    private readonly IWorldTerrainView _terrain;
    private readonly IWorldEconomyView _economy;
    private readonly IWorldInventoryView _inventory;

    internal TowerRunElement(HudSurface surface, IWorldTerrainView terrain, IWorldEconomyView economy, IWorldInventoryView inventory)
    {
        _surface = surface;
        _terrain = terrain;
        _economy = economy;
        _inventory = inventory;
    }

    private readonly TowerFloorBanner _banner = new();

    private readonly TowerRunWidget _widget = new();
    private readonly LeaveConfirm _leave = new();

    internal override void DrawSkin(SpriteBatch spriteBatch, in ElementFrame f)
    {
        TowerView run = RunCardFold.IsFolded(_terrain) ? default : _economy.Tower.View;
        float top = _surface.TopStack.Instance;
        TowerRunWidget.DrawSkin(spriteBatch, f.Skin, in run, f.Fonts.Ui, f.ViewportWidth, f.BackgroundMouse, _surface.State.PointerDown, top);
        _banner.ReduceMotion = _surface.Settings.Display.ReduceMotion;
        _banner.Follow(in run, f.AnimTime);
        _banner.DrawSkin(spriteBatch, f.Skin, in run, _inventory, f.ViewportWidth, BannerTop(top));
    }

    internal override void DrawGeometry(in ElementFrame f)
    {
        TowerView run = RunCardFold.IsFolded(_terrain) ? default : _economy.Tower.View;
        RectangleF banner = TowerFloorBanner.Box(f.ViewportWidth, BannerTop(_surface.TopStack.Instance));
        _banner.DrawGeometry(f.Geometry, f.Art, f.AnimTime, in run, _inventory, _surface.QualityInUse, in banner);
    }

    internal override void DrawText(SpriteBatch spriteBatch, in ElementFrame f)
    {
        TowerView run = RunCardFold.IsFolded(_terrain) ? default : _economy.Tower.View;
        _widget.DrawText(spriteBatch, f.Fonts.Ui, in run, f.ViewportWidth, _leave.IsAsking(Stopwatch.GetElapsedTime(0).TotalSeconds), _surface.TopStack.Instance);
        RectangleF banner = TowerFloorBanner.Box(f.ViewportWidth, BannerTop(_surface.TopStack.Instance));
        _banner.DrawText(spriteBatch, f.Skin, f.Fonts, in run, _inventory, in banner);
    }

    private static float BannerTop(float runTop) => runTop + TowerRunWidget.PanelH + TowerFloorBanner.Gap;

    internal override PlateKind HitPlate(Vector2 mouse, int windowWidth, int windowHeight)
    {
        TowerView run = _economy.Tower.View;
        (Vector2 point, int width) = _surface.ToCanvas(mouse, windowWidth);
        return run.IsRunning && !RunCardFold.IsFolded(_terrain) && TowerRunWidget.Panel(width, _surface.TopStack.Instance).Contains(point)
            ? PlateKind.Plate
            : PlateKind.None;
    }

    /// <summary>Handles a click on the run display's buttons; returns <see langword="true"/> when it took the click.</summary>
    public bool HandleTowerRunClick(IWorldTerrainView terrain, ITowerSession tower, Vector2 mousePos, int viewportWidth)
    {
        ArgumentNullException.ThrowIfNull(terrain);
        ArgumentNullException.ThrowIfNull(tower);
        (mousePos, viewportWidth) = _surface.ToCanvas(mousePos, viewportWidth);
        if (!_surface.State.IsVisible || _surface.State.Windows.HasOpen || !tower.View.IsRunning || RunCardFold.IsFolded(terrain))
        {
            return false;
        }

        if (tower.View.Phase == TowerPhase.Break && TowerRunWidget.SkipButton(viewportWidth, _surface.TopStack.Instance).Contains(mousePos))
        {
            _ = tower.TryStartNextFloor();
            return true;
        }

        if (!TowerRunWidget.LeaveButton(viewportWidth, _surface.TopStack.Instance).Contains(mousePos))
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
