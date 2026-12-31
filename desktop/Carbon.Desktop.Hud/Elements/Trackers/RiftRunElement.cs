// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Diagnostics;
using System.Numerics;
using Carbon.Desktop.Abstractions.World.Activities.Runs;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Hud.Activities.Rift;
using Carbon.Desktop.Hud.Common.Toasts;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;

namespace Carbon.Desktop.Hud.Elements.Trackers;

/// <summary>The run display of a party rift (ADR-106).</summary>
public sealed class RiftRunElement : HudElementView
{
    private readonly HudSurface _surface;
    private readonly IWorldTerrainView _terrain;
    private readonly IWorldEconomyView _economy;

    internal RiftRunElement(HudSurface surface, IWorldTerrainView terrain, IWorldEconomyView economy)
    {
        _surface = surface;
        _terrain = terrain;
        _economy = economy;
    }

    private readonly RiftRunWidget _widget = new();
    private readonly LeaveConfirm _leave = new();

    private bool _open;

    /// <summary>Gets the card's place in the top stack.</summary>
    internal TopCard CardOf(in RiftView run) => RiftRunWidget.CardOf(in run, _open);

    internal override void Prepare(in HudStep step)
    {
        RiftView run = Shown(_terrain, _economy.Rift);
        _open = RiftRunCardLayout.IsOpen(step.ViewportWidth, in run, _open, this.IsAsking, step.BackgroundMouse, _surface.TopStack.Instance);
    }

    internal override void DrawSkin(SpriteBatch spriteBatch, in HudFrame f)
    {
        RiftView run = Shown(_terrain, _economy.Rift);
        RiftRunWidget.DrawSkin(spriteBatch, f.Skin, in run, f.ViewportWidth, f.BackgroundMouse, _surface.State.PointerDown, _open, _surface.TopStack.Instance);
    }

    internal override void DrawText(SpriteBatch spriteBatch, in HudFrame f)
    {
        RiftView run = Shown(_terrain, _economy.Rift);
        _widget.DrawText(spriteBatch, f.Fonts.Ui, in run, f.ViewportWidth, _open, this.IsAsking, _surface.TopStack.Instance);
    }

    internal override PlateKind HitPlate(Vector2 mouse, int windowWidth, int windowHeight)
    {
        RiftView run = Shown(_terrain, _economy.Rift);
        (Vector2 point, int width) = _surface.ToCanvas(mouse, windowWidth);
        return run.IsRunning && RiftRunCardLayout.Panel(width, in run, _open, _surface.TopStack.Instance).Contains(point)
            ? PlateKind.Plate
            : PlateKind.None;
    }

    private bool IsAsking => _leave.IsAsking(Stopwatch.GetElapsedTime(0).TotalSeconds);

    private static RiftView Shown(IWorldTerrainView terrain, IRiftSession rift) => RunCardFold.IsFolded(terrain) ? default : rift.View;

    /// <summary>Handles a click on the rift run's card; returns <see langword="true"/> when it took the click.</summary>
    public bool HandleRiftRunClick(IWorldTerrainView terrain, IRiftSession rift, Vector2 mousePos, int viewportWidth)
    {
        ArgumentNullException.ThrowIfNull(terrain);
        ArgumentNullException.ThrowIfNull(rift);
        (mousePos, viewportWidth) = _surface.ToCanvas(mousePos, viewportWidth);
        RiftView run = rift.View;
        if (!_surface.State.IsVisible || _surface.State.Windows.HasOpen || !_open || !run.IsRunning || RunCardFold.IsFolded(terrain))
        {
            return false;
        }

        RectangleF panel = RiftRunCardLayout.Panel(viewportWidth, in run, open: true, _surface.TopStack.Instance);
        if (!RiftRunCardLayout.LeaveButton(in panel).Contains(mousePos))
        {
            return false;
        }

        if (_leave.Press(Stopwatch.GetElapsedTime(0).TotalSeconds))
        {
            _ = rift.TryLeave();
        }

        return true;
    }
}
