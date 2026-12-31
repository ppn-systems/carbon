// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.World.Activities;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Activities.Pets;
using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Ui.Skin;

namespace Carbon.Desktop.Hud.Windows.Menus;

/// <summary>The pet window (ADR-104, <c>[K]</c>): the stable, and the chosen pet on its stage.</summary>
public sealed class PetsWindow : HudWindow
{
    private readonly HudSurface _surface;
    private readonly PetChoice _choice;
    private readonly PetModalWidget _widget;

    private readonly IWorldInventoryView _inventory;
    private readonly IPetSession _pets;

    internal PetsWindow(HudSurface surface, TimeProvider time,
        IWorldInventoryView inventory, IPetSession pets)
    {
        _inventory = inventory;
        _pets = pets;
        _surface = surface;
        _choice = new PetChoice(time);
        _widget = new PetModalWidget(surface, time);
    }

    /// <summary>Gets the moment the window is showing.</summary>
    internal PetMoments Moments => _widget.Moments;

    internal override bool TakesPointerOnly => true;

    internal override int FocusPage => _choice.IsReleaseArmed ? 1 : 0;

    internal override void Render(in HudWindowFrame f)
    {
        f.DrawScrim(UiPalette.Scrim.A);
        _widget.Render(in f, _choice, _surface.State.PointerDown);
    }

    internal override bool HitCloseButton(Vector2 mouse, int width, int height) => PetWindowLayout.For(width, height).Close.Contains(mouse);

    internal override bool Contains(Vector2 mouse, int width, int height) => PetWindowLayout.For(width, height).Window.Contains(mouse);

    internal override bool HandlePointer(IWorldSession session, in HudWindowInput p)
    {
        PetWindowLayout layout = PetWindowLayout.For(p.ViewportWidth, p.ViewportHeight);
        if (layout.Close.Contains(p.Mouse) || !layout.Window.Contains(p.Mouse))
        {
            this.Registry.Close(this);
            return false;
        }

        PetTarget target = PetChoice.Hit(in layout, p.Mouse, out int index);
        _choice.Press(target, index, _inventory, _pets);
        return true;
    }

    /// <summary>Closes every window and opens the pet window.</summary>
    public void Open(IPetSession pets)
    {
        ArgumentNullException.ThrowIfNull(pets);
        this.Registry.CloseAll();
        _choice.Open(pets.View);
        _widget.Moments.Reset();
        this.Registry.Open(this);
    }

    internal override void CollectFocus(HudFocusTargets targets, IWorldSession world, int width, int height) =>
        PetChoice.Collect(targets, _inventory, _pets, PetWindowLayout.For(width, height));
}
