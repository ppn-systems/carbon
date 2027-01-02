// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.App.Abstractions.World.Ports;
using Carbon.App.Hud.Common;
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
    private readonly RevealVeil _veil;
    private readonly IWorldInventoryView _inventory;
    private readonly IBagOpenings _openings;
    private readonly Func<Vector2> _at;
    private readonly IHeroRequests _hero;
    private readonly SlotReactions _hotbar;
    private uint _told;
    private ushort _bagItemId;

    internal BagOpeningWatch(
        HudReveal reveal, IBagOpenings openings, RevealVeil veil, IHeroRequests hero, Func<Vector2> at, SlotReactions hotbar)
    {
        _reveal = reveal ?? throw new ArgumentNullException(nameof(reveal));
        _openings = openings ?? throw new ArgumentNullException(nameof(openings));
        _veil = veil ?? throw new ArgumentNullException(nameof(veil));
        _inventory = veil.Real;
        _at = at ?? throw new ArgumentNullException(nameof(at));
        _hero = hero ?? throw new ArgumentNullException(nameof(hero));
        _hotbar = hotbar ?? throw new ArgumentNullException(nameof(hotbar));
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

    private bool HoldsBag()
    {
        ItemSlot held = _inventory.GetInventorySlot(_inventory.SelectedHotbarSlot);
        return !held.IsEmpty && _inventory.Items.Rules.Items.TryGet(held.ItemId, out ItemArchetype? item) && item.BagPlaces > 0;
    }

    // A bag is used from the hand, as a press of the world uses it; where it is aimed does not matter to a bag.
    public void Repeat() => _ = _hero.TryTriggerPrimaryAction(_at());

    public void Step()
    {
        if (_openings.BagOpening is not { } opening || opening.Serial == _told)
        {
            // Only a bag in the hand can be opened, so only then are the slots worth copying to tell what arrives.
            if (this.HoldsBag())
            {
                _veil.Remember();
            }

            return;
        }

        _veil.MarkArrivals();

        _told = opening.Serial;
        _bagItemId = opening.BagItemId;
        Span<RevealPrize> prizes = stackalloc RevealPrize[Math.Min(opening.Drops.Length, RevealContent.MostPrizes)];
        for (int i = 0; i < prizes.Length; i++)
        {
            prizes[i] = new RevealPrize(opening.Drops[i].ItemId, opening.Drops[i].Count);
            _hotbar.Quiet(prizes[i].ItemId, prizes[i].Count);
        }

        if (!prizes.IsEmpty)
        {
            _reveal.Open(opening.BagItemId, _inventory.Items.GetDisplayName(opening.BagItemId), prizes, opening.Passing, this);
        }
    }
}
