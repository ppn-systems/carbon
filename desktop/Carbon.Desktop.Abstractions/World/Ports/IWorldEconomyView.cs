// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Items.Forge;
using Carbon.Maps.Building;

namespace Carbon.Desktop.Abstractions.World.Ports;

/// <summary>
/// Read-only wallet, repair/forge station proximity, enhancement feedback, and HUD toast feed query port (ISP).
/// </summary>
public interface IWorldEconomyView
{
    /// <summary>Gets the server-authoritative gold balance from the last <c>WalletChangedEvent</c>.</summary>
    long LocalPlayerGold { get; }

    /// <summary>Gets the server-authoritative diamond balance from the last <c>WalletChangedEvent</c>.</summary>
    long LocalPlayerDiamonds { get; }

    /// <summary>Gets work on items at the anvil.</summary>
    Economy.IForgeSession Forge { get; }

    /// <summary>Gets the lucky wheel.</summary>
    Economy.ILuckyWheelSession LuckyWheel { get; }

    /// <summary>Gets the party rift.</summary>
    Activities.Runs.IRiftSession Rift { get; }

    /// <summary>Gets the challenge tower.</summary>
    Activities.Runs.ITowerSession Tower { get; }

    /// <summary>Gets waystones and shrines.</summary>
    Exploration.ITravelSession Travel { get; }

    /// <summary>
    /// Returns <see langword="true"/> when a Blacksmith NPC is within <paramref name="maxDistance"/> or an intact
    /// <c>ForgeAnvil</c> within <see cref="InteractionReach.Station"/>, the server's reach (audit DUP-3).
    /// </summary>
    /// <param name="maxDistance">NPC reach in world units; the server uses <see cref="InteractionReach.TalkPx"/>.</param>
    bool IsNearForgeStation(float maxDistance = InteractionReach.TalkPx);

    /// <summary>
    /// Returns the tier (<c>repair.json → stations</c>) of the <paramref name="venue"/> in reach, as the server measures
    /// it (ADR-028): a blacksmith NPC, or a forge anvil, else a workbench, within the synced reach. <c>0</c> when
    /// none. For display only; the server re-checks.
    /// </summary>
    int GetRepairStationTier(RepairVenue venue);

}
