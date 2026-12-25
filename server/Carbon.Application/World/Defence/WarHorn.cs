// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.World;
using Carbon.Application.World.Players;
using Carbon.Contracts.Items;
using Carbon.Maps.Building.Defence;

namespace Carbon.Application.World.Defence;

/// <summary>
/// The judgment over a war horn (ADR-096): the refusals in their order, each told to the blower and costing nothing, else
/// the raid starts. Call under the world lock.
/// </summary>
internal sealed class WarHorn(
    HornGround ground, PlotClaims claims, BagLocks bags, OwedHorns owed, RaidMuster muster, RaidStatus status, DefenceRules rules)
{
    /// <summary>Gets the doors a stopping server closes; while closed, no battle starts.</summary>
    public ShutdownDoors Doors { get; init; } = new();

    /// <summary>Blows the horn where the player stands; true when a battle started and the horn is spent.</summary>
    public bool TryBlowLocked(PlayerState state)
    {
        if (!ground.TryGetBlower(state, out int tileX, out int tileY))
        {
            return false;
        }

        ulong connectionId = state.Session.ConnectionId;
        if (this.Doors.IsClosed)
        {
            // The horn stays in the bag, as the client's line for a cancelled battle says.
            return status.Refuse(connectionId, DefencePhase.Cancelled, tileX, tileY);
        }

        if (ground.Judge(state, tileX, tileY, out int postX, out int postY, out ulong ownerId) is { } refused)
        {
            return status.Refuse(connectionId, refused, postX, postY);
        }

        if (bags.IsBagLocked(connectionId))
        {
            return status.Refuse(connectionId, DefencePhase.BagLocked, postX, postY);
        }

        if (owed.IsOwedAt(postX, postY))
        {
            return status.Refuse(connectionId, DefencePhase.HornOwed, postX, postY);
        }

        if (claims.Judge(postX, postY, ownerId, out ushort seconds) is { } claimed)
        {
            return status.Refuse(connectionId, claimed, postX, postY, seconds);
        }

        muster.Start(state, postX, postY, ownerId, rules);
        return true;
    }
}
