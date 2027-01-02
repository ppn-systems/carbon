// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using Carbon.App.Abstractions.Hud;
using Carbon.App.Abstractions.World;
using Carbon.App.Abstractions.World.Ports;
using Carbon.App.Abstractions.World.Social;
using Carbon.App.Rendering.World;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Maps.Charges;
using Carbon.Maps.Data;
using Carbon.Maps.Streaming;

namespace Carbon.App.Gameplay.Input;

/// <summary>
/// Where the charge in hand would be set down (ADR-229 D3), asked by the press and by the picture of it alike. It decides
/// nothing: the server judges by the same rule. Allocates nothing.
/// </summary>
internal sealed class ChargeAiming(IWorldInventoryView inventory, IWorldTerrainView terrain, IWorldCombatView combat, IDuelSession duels)
{
    /// <summary>Gets the charge in hand, if that is what the hand holds.</summary>
    public bool TryGetHeld([NotNullWhen(true)] out ItemChargeConfig? charge)
    {
        charge = inventory.TryGetHeld(out ItemArchetype? item) ? item.Charge : null;
        return charge is not null;
    }

    /// <summary>Judges the tile <paramref name="cursor"/> is on, and gives its centre.</summary>
    public ChargeSpot Judge(ChunkWorld2D world, Vector2 cursor, ItemChargeConfig charge, out int tileX, out int tileY)
    {
        ArgumentNullException.ThrowIfNull(world);
        (tileX, tileY) = TileSpace.TileOf(cursor, world.TileSize);
        return ChargeSpotRule.Judge(world, terrain.LocalPlayerInterpolatedPosition, tileX, tileY, charge.SetDownTiles);
    }

    /// <summary>Gets the notice that says why <paramref name="held"/> cannot be used now, if it cannot.</summary>
    public HudNotice? Refusal(in ItemSlot held) => ItemUseRules.Refusal(inventory, terrain, combat, in held, duels.Current);

    /// <summary>
    /// Gets what to show for a pointer on the open world: nothing without a charge in hand, while the own one burns or
    /// while the hero is down.
    /// </summary>
    public ChargeAim Look(Vector2 cursor)
    {
        if (!this.TryGetHeld(out ItemChargeConfig? charge) || terrain.TryGetChunkWorld() is not { } world ||
            terrain.Hazards.Charges.IsOwnBurning || combat.Death.IsDown)
        {
            return default;
        }

        ChargeSpot spot = this.Judge(world, cursor, charge, out int tileX, out int tileY);
        ItemSlot held = inventory.GetInventorySlot(inventory.SelectedHotbarSlot);
        bool refused = spot != ChargeSpot.Free || this.Refusal(in held) is not null;
        return new ChargeAim(IsShown: true, refused, tileX, tileY, charge.ReachTiles);
    }

    /// <summary>Gets the key of the words for a tile that takes no charge.</summary>
    public static string ReasonKey(ChargeSpot spot) => spot switch
    {
        ChargeSpot.TooFar => "hud.charge.too_far",
        ChargeSpot.Hidden => "hud.charge.behind_wall",
        ChargeSpot.Free or ChargeSpot.Taken or _ => "hud.charge.no_room",
    };
}
