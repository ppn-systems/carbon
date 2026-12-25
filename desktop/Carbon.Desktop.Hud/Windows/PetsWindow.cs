// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Session;
using System.Numerics;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Hud.Pets;

namespace Carbon.Desktop.Hud.Windows;

/// <summary>The pet window (ADR-104).</summary>
public sealed class PetsWindow : HudWindow
{
    private readonly HudSurface _surface;
    private readonly PetWindowWidget _widget = new();

    internal PetsWindow(HudSurface surface) => _surface = surface;

    internal override HudModalKind Kind => HudModalKind.Pets;

    internal override int FocusPage => _widget.IsReleaseArmed ? 1 : 0;

    internal override void Render(in HudWindowFrame f)
    {
        f.DrawScrim(138);
        _widget.Render(f.SpriteBatch, f.Geometry, f.Skin, f.Font, f.ScreenProj, f.World, f.Art, f.ViewportWidth, f.ViewportHeight, f.Mouse, f.AnimTime, _surface.State.PointerDown);
    }

    internal override bool HitCloseButton(Vector2 mouse, int width, int height) => PetWindowLayout.Close(width, height).Contains(mouse);

    internal override bool Contains(Vector2 mouse, int width, int height) => PetWindowLayout.Contains(mouse, width, height);

    internal override bool HandlePointer(in HudPointer p)
    {
        if (!_widget.HandleClick(p.Mouse, p.World, p.Controller, p.ViewportWidth, p.ViewportHeight))
        {
            _surface.State.ShowPetModal = false;
            return false;
        }

        return true;
    }

    /// <summary>Closes every window and opens the pet window.</summary>
    public void Open(IWorldReadModel world)
    {
        _surface.State.CloseAllModals();
        _widget.OnOpened(world);
        _surface.State.ShowPetModal = true;
    }

    internal override void CollectFocus(HudFocusTargets targets, IWorldSession world, int width, int height)
    {
        for (int i = 0; i < world.Pets.View.Slots.Count; i++)
        {
            targets.Add(PetWindowLayout.Row(width, height, i));
        }

        for (int i = 0; i < 3 && world.Pets.View.Slots.Count > 0; i++)
        {
            targets.Add(PetWindowLayout.Button(width, height, i));
        }

        targets.Add(PetWindowLayout.Close(width, height));
    }
}
