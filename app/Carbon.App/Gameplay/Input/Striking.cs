// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.App.Abstractions.Hud;
using Carbon.App.Abstractions.Localization;
using Carbon.App.Abstractions.World;
using Carbon.App.Abstractions.World.Ports;
using Carbon.App.Abstractions.World.Social;
using Carbon.App.Hud.Composition;
using Carbon.Contracts.Items.Inventory;
using Carbon.App.Gameplay.Input.WorldPresses;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Maps.Building;

namespace Carbon.App.Gameplay.Input;

/// <summary>
/// The attack: the press that strikes, the strikes repeated while it is held, and the reason given when the server would
/// refuse the item in hand. A press that struck is the world's until it is let go; every other press is someone else's.
/// </summary>
internal sealed class Striking(
    IWorldInventoryView inventory,
    IWorldTerrainView terrain,
    IWorldCombatView combat,
    IHeroRequests hero,
    IDuelSession duels,
    HudOverlay hud,
    PointerOverHud pointer,
    ChargeAiming charges) : IPressHandler
{
    private bool _pressIsTheWorlds;

    /// <summary>Hears of one frame of the attack input, also of those in which the world takes no input.</summary>
    /// <param name="pressed">Whether a press began this frame.</param>
    /// <param name="down">Whether it is held.</param>
    public void Hear(bool pressed, bool down)
    {
        if (pressed || !down)
        {
            _pressIsTheWorlds = false;
        }
    }

    /// <summary>Takes a held press away from the world: it strikes no more until it is pressed again.</summary>
    public void LetGo() => _pressIsTheWorlds = false;

    public bool TryHandle(in WorldPress press)
    {
        if (!press.Input.AttackPressed)
        {
            return false;
        }

        this.Press(press.Cursor);
        return true;
    }

    /// <summary>A new press that strikes at <paramref name="aim"/>: held, it strikes again.</summary>
    public void Press(Vector2 aim)
    {
        _pressIsTheWorlds = true;
        this.Strike(aim);
    }

    /// <summary>Strikes again for a press of the world still held, unless the pointer or the item forbids it.</summary>
    public void Repeat(in WorldPress press)
    {
        if (_pressIsTheWorlds && press.Input.AttackDown && !press.Input.AttackPressed && !press.Input.PingHeld &&
            !combat.Pose.Action.IsActive && !hud.State.BuildPalette.HasActiveTool &&
            !pointer.IsOver(in press) && !this.RepeatIsBlocked())
        {
            this.Strike(press.Cursor);
        }
    }

    // Holding the button must not use a consumable or a kit again, nor reel at once.
    private bool RepeatIsBlocked() =>
        inventory.TryGetHeld(out ItemArchetype? item) &&
        (item.Category is ItemCategory.Consumable or ItemCategory.Placeable || (item.Capabilities & ToolCapabilities.Fishing) != 0);

    // The server says nothing when it will not use an item, so the reason is said here and nothing is sent or played.
    private void Strike(Vector2 aim)
    {
        ItemSlot held = inventory.GetInventorySlot(inventory.SelectedHotbarSlot);
        if (ItemUseRules.Refusal(inventory, terrain, combat, in held, duels.Current) is { } refusal)
        {
            hud.Toasts.Push(refusal.Text, refusal.Tone);
            return;
        }

        if (charges.TryGetHeld(out ItemChargeConfig? charge))
        {
            this.SetDown(aim, charge);
            return;
        }

        _ = hero.TryTriggerPrimaryAction(aim);
    }

    // A tile that takes no charge is said here too, and nothing is sent.
    private void SetDown(Vector2 aim, ItemChargeConfig charge)
    {
        if (terrain.TryGetChunkWorld() is not { } world)
        {
            return;
        }

        ChargeSpot spot = charges.Judge(world, aim, charge, out int tileX, out int tileY);
        if (spot != ChargeSpot.Free)
        {
            hud.Toasts.Push(GameText.Get(ChargeAiming.ReasonKey(spot)), NoticeTone.Warning);
            return;
        }

        if (hero.TryTriggerPrimaryAction(aim))
        {
            terrain.Hazards.Charges.Asked(ChargeSpotRule.CentreOf(tileX, tileY, world.TileSize));
        }
    }
}
