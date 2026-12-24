// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Contracts.Common;
using Carbon.Maps.Building;
using Carbon.Desktop.Abstractions.Hud;

namespace Carbon.Desktop.Abstractions.World;

/// <summary>
/// Read-only wallet, repair/forge station proximity, enhancement feedback, and HUD toast feed query port (ISP).
/// </summary>
public interface IWorldEconomyView
{
    /// <summary>Gets the server-authoritative gold balance from the last <c>WalletSync</c>.</summary>
    long LocalPlayerGold { get; }

    /// <summary>Gets the server-authoritative diamond balance from the last <c>WalletSync</c>.</summary>
    long LocalPlayerDiamonds { get; }

    /// <summary>Gets remaining seconds for the forge outcome feedback pulse (&gt; 0 after upgrade attempt).</summary>
    float ForgeFeedbackTimer { get; }

    /// <summary>Gets the server-rolled outcome of the most recent forge attempt (ADR-024).</summary>
    EnhancementOutcome LastForgeOutcome => EnhancementOutcome.None;

    /// <summary>Gets the item level after the most recent forge attempt (<c>0</c> when destroyed).</summary>
    byte LastForgeNewLevel => 0;

    /// <summary>Gets a counter that increases with every forge result, so the UI can start one outcome effect per result.</summary>
    uint ForgeResultSerial => 0U;

    /// <summary>Gets the most recent Enchanting panel result (ADR-052).</summary>
    EnchantOutcomeView LastEnchantResult => default;

    /// <summary>Gets a counter that increases with every Enchanting panel result, so the panel plays one effect per result.</summary>
    uint EnchantResultSerial => 0U;

    /// <summary>Gets whether a Lucky Wheel spin request is currently awaiting a server reply (ADR-082).</summary>
    bool IsLuckyWheelSpinPending => false;

    /// <summary>Gets the most recent Lucky Wheel spin outcome from the server (ADR-082).</summary>
    LuckyWheelOutcomeView LastLuckyWheelResult => default;

    /// <summary>Gets a counter that increases with every Lucky Wheel spin reply so the wheel starts one animation per result.</summary>
    uint LuckyWheelResultSerial => 0U;

    /// <summary>Gets the challenge tower as the server last told it (ADR-095).</summary>
    TowerView Tower => default;

    /// <summary>Gets the party rift as the server last told it (ADR-106).</summary>
    RiftView Rift => default;

    /// <summary>Gets the last waystone list the server sent (ADR-126).</summary>
    Travel.WaystoneView Waystones => default;

    /// <summary>Gets the shrines the character used today (ADR-126).</summary>
    Travel.ShrineView Shrines => default;

    /// <summary>
    /// Returns <see langword="true"/> when a Blacksmith NPC is within <paramref name="maxDistance"/> or an intact
    /// <c>ForgeAnvil</c> within <see cref="StationReach.StructureTiles"/> tiles, the server's reach (audit DUP-3).
    /// </summary>
    /// <param name="maxDistance">NPC reach in world units; the server uses <see cref="StationReach.NpcPx"/>.</param>
    bool IsNearForgeStation(float maxDistance = StationReach.NpcPx);

    /// <summary>
    /// Returns the tier (<c>repair.json → stations</c>) of the <paramref name="venue"/> in reach, as the server measures
    /// it (ADR-028): a blacksmith NPC, or a forge anvil, else a workbench, within the synced reach. <c>0</c> when
    /// none. For display only; the server re-checks.
    /// </summary>
    int GetRepairStationTier(RepairVenue venue) => 0;

    /// <summary>Drains recent loot, craft, or warning toast notifications for the HUD feed.</summary>
    void DrainHudNotifications(List<HudNotice> destination);
}
