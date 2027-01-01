// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.World.Snapshots.Environment;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Activities;
using Carbon.Application.World.Replication;
using Carbon.Application.World.Replication.Messages.Player;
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
        this.TellAnglerLocked(angler.Session.ConnectionId, FishingPhase.Waiting, in line);
        this.TellOthersLocked(angler, SeenCast.Thrown, in line, 0);
    }

    /// <summary>A fish is on the hook. The angler's alone to know (ADR-153 D2).</summary>
    public void BitLocked(PlayerState angler, in FishingLine line) =>
        this.TellAnglerLocked(angler.Session.ConnectionId, FishingPhase.Bite, in line);

    /// <summary>The strike was in time: the angler gets the contest, the others that one runs (ADR-208 D10).</summary>
    public void StruckLocked(PlayerState angler, in FishingLine line)
    {
        this.TellAnglerLocked(angler.Session.ConnectionId, FishingPhase.Fighting, in line);
        outbound.Pending.FishFights.Add(new OutboundFishFight(angler.Session.ConnectionId, line.Fight!.Setup));
        this.TellOthersLocked(angler, SeenCast.Fighting, in line, 0);
    }

    /// <summary>The line is in.</summary>
    /// <param name="angler">Whose line it was.</param>
    /// <param name="line">The line as it stood, its phase the one before the end.</param>
    /// <param name="result">How it ended.</param>
    /// <param name="caught">What it brought up.</param>
    public void EndedLocked(PlayerState angler, in FishingLine line, FishingPhase result, in CatchReport caught)
    {
        this.TellAnglerLocked(angler.Session.ConnectionId, result, in line, in caught);
        SeenCast seen = EndSeenByOthers.Of(line.Phase, result);
        this.TellOthersLocked(
            angler, seen, in line,
            seen == SeenCast.Landed ? (ushort)caught.ItemId : (ushort)0, seen == SeenCast.Landed ? caught.Size : FishSize.None);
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
            offset, count, networkId, seen, angler.Fishing.TileX, angler.Fishing.TileY, 0, FishSize.None));
    }

    private void TellOthersLocked(PlayerState angler, SeenCast cast, in FishingLine line, ushort itemId, FishSize size = FishSize.None)
    {
        if (onlookers.TryStageLocked(angler, out int offset, out int count))
        {
            outbound.Pending.AnglersSeen.Add(new OutboundAnglerSeen(
                offset, count, angler.Session.PlayerNetworkId, cast, line.TileX, line.TileY, itemId, size));
        }
    }

    private void TellAnglerLocked(ulong connectionId, FishingPhase phase, in FishingLine line, in CatchReport caught = default) =>
        outbound.Pending.FishingStatuses.Add(new OutboundFishingStatus(
            connectionId,
            new FishingStatusSnapshot(
                phase,
                TileX: line.TileX,
                TileY: line.TileY,
                ItemId: caught.ItemId,
                IsPerfect: caught.IsPerfect,
                Grams: caught.Grams,
                Size: caught.Size,
                IsRecord: caught.IsRecord,
                BaitId: line.BaitId)));
}
