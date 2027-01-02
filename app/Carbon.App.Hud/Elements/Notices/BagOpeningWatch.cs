// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.App.Abstractions.World.Ports;
using Carbon.App.Hud.Reveal;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;

namespace Carbon.App.Hud.Elements.Notices;

/// <summary>
/// Hands each bag the server says was opened to the reveal, once (ADR-230 D7), and opens the next one from there while
/// the hero still holds one of the same kind and has room.
/// </summary>
internal sealed class BagOpeningWatch : IRevealRepeat
{
    private readonly HudReveal _reveal;
    private readonly IWorldInventoryView _inventory;
    private readonly IWorldReadModel _world;
    private readonly IHeroRequests _hero;
    private uint _told;
    private ushort _bagItemId;

    internal BagOpeningWatch(HudReveal reveal, IWorldReadModel world, IHeroRequests hero)
    {
        _reveal = reveal ?? throw new ArgumentNullException(nameof(reveal));
        _world = world ?? throw new ArgumentNullException(nameof(world));
        _inventory = world;
        _hero = hero ?? throw new ArgumentNullException(nameof(hero));
    }

    public bool CanRepeat
    {
        get
        {
            ItemSlot held = _inventory.GetInventorySlot(_inventory.SelectedHotbarSlot);
            if (held.IsEmpty || held.ItemId != _bagItemId || !_inventory.Items.Rules.Items.TryGet(held.ItemId, out ItemArchetype? bag))
            {
                return false;
            }

            int empty = 0;
            for (int i = 0; i < PlayerInventoryLayout.BagLimit; i++)
            {
                if (_inventory.GetInventorySlot(i).IsEmpty)
                {
                    empty++;
                }
            }

            return ItemBagRoom.Fits(empty, held.Quantity, bag.BagPlaces);
        }
    }

    // A bag is used from the hand, as a press of the world uses it; where it is aimed does not matter to a bag.
    public void Repeat() => _ = _hero.TryTriggerPrimaryAction(_world.LocalPlayerInterpolatedPosition);

    public void Step()
    {
        if (_inventory.BagOpening is not { } opening || opening.Serial == _told)
        {
            return;
        }

        _told = opening.Serial;
        _bagItemId = opening.BagItemId;
        Span<RevealPrize> prizes = stackalloc RevealPrize[Math.Min(opening.Drops.Length, RevealContent.MostPrizes)];
        for (int i = 0; i < prizes.Length; i++)
        {
            prizes[i] = new RevealPrize(opening.Drops[i].ItemId, opening.Drops[i].Count);
        }

        if (!prizes.IsEmpty)
        {
            _reveal.Open(opening.BagItemId, _inventory.Items.GetDisplayName(opening.BagItemId), prizes, opening.Passing, this);
        }
    }
}
