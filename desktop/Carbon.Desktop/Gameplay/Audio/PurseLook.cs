// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Audio.Tracking;
using Carbon.Items.Containers;

namespace Carbon.Desktop.Gameplay.Audio;

/// <summary>Reads what the hero owns, so that gain and growth are heard.</summary>
internal static class PurseLook
{
    /// <summary>The hero's wallet, bag size and power realm.</summary>
    public static HeroPurse Of(IWorldTerrainView terrain, IWorldCombatView combat, IWorldEconomyView economy, ReadOnlySpan<ItemSlot> bag) => new(
        economy.LocalPlayerGold,
        economy.LocalPlayerDiamonds,
        BagTally.Count(bag),
        terrain.IsReady ? (combat.Progression.Current?.PowerRealms.ResolveTier(combat.LocalPlayerPower) ?? (ushort)1) : (ushort)0);
}
