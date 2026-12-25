// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Hud.Rift;
using Carbon.Graphics.Batching.Sprites;

using System;
using System.Diagnostics;
using System.Numerics;
using Carbon.Contracts.Items;
namespace Carbon.Desktop.Hud.Elements;

/// <summary>The run display of a party rift (ADR-106).</summary>
public sealed class RiftRunElement : HudElementView
{
    private readonly HudSurface _surface;

    internal RiftRunElement(HudSurface surface) => _surface = surface;

    private readonly RiftRunWidget _widget = new();
    private readonly LeaveConfirm _leave = new();

    internal override HudElement Element => HudElement.RiftRun;

    internal override void DrawSkin(SpriteBatch spriteBatch, in HudFrame f)
    {
        RiftView run = RunCardFold.IsFolded(f.World) ? default : f.World.Rift;
        RiftRunWidget.DrawSkin(spriteBatch, f.Skin, in run, f.ViewportWidth, f.BackgroundMouse, _surface.State.PointerDown, _surface.TopStack.Instance);
    }

    internal override void DrawText(SpriteBatch spriteBatch, in HudFrame f)
    {
        RiftView run = RunCardFold.IsFolded(f.World) ? default : f.World.Rift;
        _widget.DrawText(spriteBatch, f.Fonts.Ui, in run, f.ViewportWidth, _leave.IsAsking(Stopwatch.GetElapsedTime(0).TotalSeconds), _surface.TopStack.Instance);
    }

    internal override PlateKind HitPlate(IWorldReadModel world, Vector2 mouse, int windowWidth, int windowHeight)
    {
        RiftView run = world.Rift;
        (Vector2 point, int width) = _surface.ToCanvas(mouse, windowWidth);
        return run.IsRunning && !RunCardFold.IsFolded(world) && RiftRunWidget.Panel(width, RiftRunWidget.Rows(in run), _surface.TopStack.Instance).Contains(point)
            ? PlateKind.Plate
            : PlateKind.None;
    }

    /// <summary>Handles a click on the rift run's Leave button; returns <see langword="true"/> when it took the click.</summary>
    public bool HandleRiftRunClick(IWorldReadModel world, IGameplayController controller, Vector2 mousePos, int viewportWidth)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(controller);
        (mousePos, viewportWidth) = _surface.ToCanvas(mousePos, viewportWidth);
        if (!_surface.State.IsVisible || _surface.State.HasActiveModal || !world.Rift.IsRunning || RunCardFold.IsFolded(world) || !RiftRunWidget.LeaveButton(viewportWidth, _surface.TopStack.Instance).Contains(mousePos))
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
