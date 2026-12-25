// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Hud.Rift;
using Carbon.Graphics.Batching.Sprites;

using System;
using System.Diagnostics;
using System.Numerics;
using Carbon.Contracts.Items;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Elements;

/// <summary>The run display of a party rift (ADR-106).</summary>
public sealed class RiftRunElement : HudElementView
{
    private readonly HudSurface _surface;

    internal RiftRunElement(HudSurface surface) => _surface = surface;

    private readonly RiftRunWidget _widget = new();
    private readonly LeaveConfirm _leave = new();

    private bool _open;

    internal override HudElement Element => HudElement.RiftRun;

    /// <summary>Gets the card's place in the top stack.</summary>
    internal TopCard CardOf(in RiftView run) => RiftRunWidget.CardOf(in run, _open);

    internal override void Prepare(in HudStep step)
    {
        RiftView run = Shown(step.World);
        _open = RiftRunCardLayout.IsOpen(step.ViewportWidth, in run, _open, this.IsAsking, step.BackgroundMouse, _surface.TopStack.Instance);
    }

    internal override void DrawSkin(SpriteBatch spriteBatch, in HudFrame f)
    {
        RiftView run = Shown(f.World);
        RiftRunWidget.DrawSkin(spriteBatch, f.Skin, in run, f.ViewportWidth, f.BackgroundMouse, _surface.State.PointerDown, _open, _surface.TopStack.Instance);
    }

    internal override void DrawText(SpriteBatch spriteBatch, in HudFrame f)
    {
        RiftView run = Shown(f.World);
        _widget.DrawText(spriteBatch, f.Fonts.Ui, in run, f.ViewportWidth, _open, this.IsAsking, _surface.TopStack.Instance);
    }

    internal override PlateKind HitPlate(IWorldReadModel world, Vector2 mouse, int windowWidth, int windowHeight)
    {
        RiftView run = Shown(world);
        (Vector2 point, int width) = _surface.ToCanvas(mouse, windowWidth);
        return run.IsRunning && RiftRunCardLayout.Panel(width, in run, _open, _surface.TopStack.Instance).Contains(point)
            ? PlateKind.Plate
            : PlateKind.None;
    }

    private bool IsAsking => _leave.IsAsking(Stopwatch.GetElapsedTime(0).TotalSeconds);

    private static RiftView Shown(IWorldReadModel world) => RunCardFold.IsFolded(world) ? default : world.Rift;

    /// <summary>Handles a click on the rift run's card; returns <see langword="true"/> when it took the click.</summary>
    public bool HandleRiftRunClick(IWorldReadModel world, IGameplayController controller, Vector2 mousePos, int viewportWidth)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(controller);
        (mousePos, viewportWidth) = _surface.ToCanvas(mousePos, viewportWidth);
        RiftView run = world.Rift;
        if (!_surface.State.IsVisible || _surface.State.HasActiveModal || !_open || !run.IsRunning || RunCardFold.IsFolded(world))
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
            _ = controller.TrySendRiftCommand(RiftAction.Leave, 0UL, 0);
        }

        return true;
    }
}
