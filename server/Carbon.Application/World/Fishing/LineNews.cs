// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Players;
using Carbon.Application.World.Replication;
using Carbon.Application.World.Replication.Messages;
using Carbon.Contracts.Adventures.Fishing;

namespace Carbon.Application.World.Fishing;

/// <summary>
/// Who hears what of a line: it is told that one was thrown, that a fish bit, that it was struck and how it ended, and
/// stages the messages.
/// Called only under the world lock.
/// </summary>
internal sealed class LineNews(PlayerRegistry players, OutboundTickBuffer outbound, Onlookers onlookers)
{
    /// <summary>A line is in the water.</summary>
    public void ThrownLocked(PlayerState angler, in FishingLine line)
    {
        this.TellAnglerLocked(angler.Session.ConnectionId, FishingPhase.Waiting, line.TileX, line.TileY, 0U);
        this.TellOthersLocked(angler, SeenCast.Thrown, in line, 0);
    }

    /// <summary>A fish is on the hook. The angler's alone to know (ADR-153 D2).</summary>
    public void BitLocked(PlayerState angler, in FishingLine line) =>
        this.TellAnglerLocked(angler.Session.ConnectionId, FishingPhase.Bite, line.TileX, line.TileY, 0U);

    /// <summary>The strike was in time: the angler gets the contest, the others that one runs (ADR-208 D10).</summary>
    public void StruckLocked(PlayerState angler, in FishingLine line)
    {
        this.TellAnglerLocked(angler.Session.ConnectionId, FishingPhase.Fighting, line.TileX, line.TileY, 0U);
        outbound.Pending.FishFights.Add(new OutboundFishFight(angler.Session.ConnectionId, line.Fight!.Setup));
        this.TellOthersLocked(angler, SeenCast.Fighting, in line, 0);
    }

    /// <summary>The line is in.</summary>
    /// <param name="angler">Whose line it was.</param>
    /// <param name="line">The line as it stood, its phase the one before the end.</param>
    /// <param name="result">How it ended.</param>
    /// <param name="itemId">The fish of a catch, else 0.</param>
    /// <param name="isPerfect">Whether a catch was won without the zone leaving the mark.</param>
    public void EndedLocked(PlayerState angler, in FishingLine line, FishingPhase result, uint itemId, bool isPerfect)
    {
        this.TellAnglerLocked(angler.Session.ConnectionId, result, line.TileX, line.TileY, itemId, isPerfect);
        SeenCast seen = EndSeenByOthers.Of(line.Phase, result);
        this.TellOthersLocked(angler, seen, in line, seen == SeenCast.Landed ? (ushort)itemId : (ushort)0);
    }

    /// <summary>
    /// <paramref name="networkId"/> came into an observer's view. With a line out, that observer alone is told it lies
    /// there (ADR-153 D5).
    /// </summary>
    public void ArrivedLocked(ulong observerConnectionId, ulong networkId)
    {
        if (!players.TryGetByNetworkId(networkId, out PlayerState? angler) || !angler.Fishing.IsActive ||
            angler.Session.ConnectionId == observerConnectionId)
        {
            return;
        }

        OutboundBatch pending = outbound.Pending;
        (int offset, int count) = pending.AddRecipient(observerConnectionId);
        SeenCast seen = angler.Fishing.Phase == FishingPhase.Fighting ? SeenCast.Fighting : SeenCast.Lying;
        pending.AnglersSeen.Add(new OutboundAnglerSeen(
            offset, count, networkId, seen, angler.Fishing.TileX, angler.Fishing.TileY, 0));
    }

    private void TellOthersLocked(PlayerState angler, SeenCast cast, in FishingLine line, ushort itemId)
    {
        if (onlookers.TryStageLocked(angler, out int offset, out int count))
        {
            outbound.Pending.AnglersSeen.Add(new OutboundAnglerSeen(
                offset, count, angler.Session.PlayerNetworkId, cast, line.TileX, line.TileY, itemId));
        }
    }

    private void TellAnglerLocked(ulong connectionId, FishingPhase phase, int tileX, int tileY, uint itemId, bool isPerfect = false) =>
        outbound.Pending.FishingStatuses.Add(new OutboundFishingStatus(connectionId, phase, tileX, tileY, itemId, isPerfect));
}
