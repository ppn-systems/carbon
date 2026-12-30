// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.World.Snapshots.Combat;
using Carbon.Application.World.Core;
using Carbon.Application.World.Players;
using Carbon.Application.World.Replication;
using Carbon.Application.World.Replication.Messages.Combat;
using Carbon.Contracts.Entities.Duels;

namespace Carbon.Application.World.Duels;

/// <summary>What the two players of a duel are told, each from their own side.</summary>
/// <param name="players">Players in the world.</param>
/// <param name="outbound">Outbound tick buffer.</param>
/// <param name="clock">The world clock.</param>
/// <param name="tileSize">Tile size in world units.</param>
/// <param name="tickRate">World ticks per second.</param>
internal sealed class DuelAnnouncer(PlayerRegistry players, OutboundTickBuffer outbound, IWorldClock clock, float tileSize, ushort tickRate)
{
    /// <summary>Tells both players how the duel stands.</summary>
    public void Both(ActiveDuel duel)
    {
        this.Status(duel, 0, DuelResult.None);
        this.Status(duel, 1, DuelResult.None);
    }

    /// <summary>Tells both players the time left, on every whole second.</summary>
    public void EverySecond(ActiveDuel duel, ulong now)
    {
        if (now % tickRate == 0UL)
        {
            this.Both(duel);
        }
    }

    /// <summary>Queues the duel as <paramref name="side"/> sees it, when that player is still in the world.</summary>
    public void Status(ActiveDuel duel, int side, DuelResult result)
    {
        ulong connectionId = duel.ConnectionOf(side);
        if (!players.TryGetByConnection(connectionId, out _))
        {
            return;
        }

        _ = players.TryGetByConnection(duel.ConnectionOf(1 - side), out PlayerState? other);
        ulong now = clock.CurrentTick;
        outbound.Pending.DuelStatuses.Add(new OutboundDuelStatus(
            connectionId,
            new DuelStatusSnapshot(
                duel.Phase,
                result,
                side == 1,
                other?.Session.PlayerNetworkId ?? 0UL,
                duel.Center.X,
                duel.Center.Y,
                ActiveDuel.RingTiles * tileSize,
                this.Milliseconds(duel.TicksLeft(now)),
                this.Milliseconds(duel.ReturnTicksLeft(side, now)))));
    }

    /// <summary>Tells one player why there is no duel.</summary>
    /// <returns><paramref name="result"/>.</returns>
    public DuelResult Refusal(ulong connectionId, DuelResult result, PlayerState? other)
    {
        outbound.Pending.DuelStatuses.Add(new OutboundDuelStatus(
            connectionId,
            new DuelStatusSnapshot(
                DuelPhase.Ended,
                result,
                false,
                other?.Session.PlayerNetworkId ?? 0UL,
                0f,
                0f,
                0f,
                0U,
                0U)));
        return result;
    }

    private uint Milliseconds(ulong ticks) => (uint)(ticks * 1000UL / tickRate);
}
