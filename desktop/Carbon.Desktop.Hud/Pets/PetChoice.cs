// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Entities.Pets;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Pets;
using Carbon.Desktop.Hud.Rift;
using Carbon.Desktop.Hud.Windows;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;

namespace Carbon.Desktop.Hud.Pets;

/// <summary>Which pet the window shows and what a press on it asks of the server; releasing asks first.</summary>
/// <param name="time">The clock the release question runs on.</param>
internal sealed class PetChoice(TimeProvider time)
{
    // The question is about one pet: its place, how many stand in the stable and its species there.
    private readonly AskFirst<(int Slot, int Count, ushort Species)> _release = new(LeaveConfirm.MaxSeconds);
    private (int Slot, int Count, ushort Species) _chosen;

    public int Selected { get; private set; }

    /// <summary>Gets whether the next press on release lets the chosen pet go.</summary>
    public bool IsReleaseArmed => _release.IsAsking(this.Now) && _release.WasAskedAbout(_chosen);

    private double Now => time.GetElapsedTime(0).TotalSeconds;

    /// <summary>Chooses the pet that is out, else the first.</summary>
    public void Open(PetView pets)
    {
        this.Selected = Math.Max(0, pets.ActiveSlot);
        _release.Reset();
    }

    /// <summary>Keeps the choice on a pet that is there, and takes the question back when another one stands there.</summary>
    public void Follow(PetView pets)
    {
        this.Selected = Math.Clamp(this.Selected, 0, Math.Max(0, pets.Slots.Count - 1));
        ushort species = this.Selected < pets.Slots.Count ? pets.Slots[this.Selected].Species : (ushort)0;
        _chosen = (this.Selected, pets.Slots.Count, species);
        if (!_release.WasAskedAbout(_chosen))
        {
            _release.Reset();
        }
    }

    public static ItemSlot Held(IWorldReadModel world)
    {
        Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        world.CopyInventorySlots(slots);
        return slots[world.SelectedHotbarSlot];
    }

    /// <summary>Takes a press at a place of the window.</summary>
    public void Press(PetTarget target, int index, IWorldReadModel world)
    {
        PetView pets = world.Pets.View;
        this.Follow(pets);
        if (target == PetTarget.Cell && index < pets.Slots.Count)
        {
            this.Selected = index;
            _release.Reset();
            return;
        }

        if (this.Selected >= pets.Slots.Count)
        {
            return;
        }

        byte slot = (byte)this.Selected;
        if (target == PetTarget.Primary)
        {
            _release.Reset();
            _ = world.Pets.TrySend(pets.ActiveSlot == this.Selected ? PetAction.Dismiss : PetAction.Summon, slot, 0);
        }
        else if (target == PetTarget.Feed && !Held(world).IsEmpty)
        {
            _release.Reset();
            _ = world.Pets.TrySend(PetAction.Feed, slot, world.SelectedHotbarSlot);
        }
        else if (target == PetTarget.Release && _release.Press(_chosen, this.Now))
        {
            _ = world.Pets.TrySend(PetAction.Release, slot, 0);
        }
    }

    /// <summary>Lists what can be pressed, in reading order: no free place, no Feed with an empty hand.</summary>
    public static void Collect(HudFocusTargets targets, IWorldReadModel world, in PetWindowLayout layout)
    {
        int pets = Math.Min(world.Pets.View.Slots.Count, PetWindowLayout.Cells);
        for (int i = 0; i < pets; i++)
        {
            targets.Add(layout.Cell(i));
        }

        if (pets > 0)
        {
            targets.Add(layout.Release);
            targets.Add(layout.Primary);
            if (!Held(world).IsEmpty)
            {
                targets.Add(layout.Feed);
            }
        }

        targets.Add(layout.Close);
    }

    /// <summary>Gets the place under <paramref name="point"/>, and which cell it is.</summary>
    public static PetTarget Hit(in PetWindowLayout layout, System.Numerics.Vector2 point, out int index)
    {
        for (index = 0; index < PetWindowLayout.Cells; index++)
        {
            if (layout.Cell(index).Contains(point))
            {
                return PetTarget.Cell;
            }
        }

        return layout.Primary.Contains(point) ? PetTarget.Primary
            : layout.Feed.Contains(point) ? PetTarget.Feed
            : layout.Release.Contains(point) ? PetTarget.Release
            : PetTarget.None;
    }
}
