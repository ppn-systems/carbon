// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Commerce;
using Carbon.Abstractions.World.Commerce.Trading;
using Carbon.Abstractions.World.Snapshots.Combat;
using Carbon.Abstractions.World.Travel;
using Carbon.Application.Auction;
using Carbon.Application.Mail;
using Carbon.Application.World;
using Carbon.Application.World.PlayerTrade;
using Carbon.Contracts.Common;
using Carbon.Contracts.Items.Auctions;
using Carbon.Contracts.Items.Mail;

namespace Carbon.Host.Tests;

/// <summary>
/// Each feature's verbs behind one value, for tests that run the same steps over several of them. Production code has
/// one method for one verb.
/// </summary>
internal static class WorldAsks
{
    public enum Bounty
    {
        Query,
        Accept,
        Claim,
        Abandon,
    }

    public enum Rift
    {
        Query,
        Open,
        Agree,
        Decline,
        Leave,
    }

    public enum Tower
    {
        Query,
        Enter,
        Leave,
        Claim,
        Next,
    }

    public enum Treasure
    {
        Dig,
        GiveUp,
    }

    public enum Waystone
    {
        List,
        Rename,
    }

    public static ValueTask<WorldBountyOutcome> AskBountyAsync(
        this IWorldBountyService bounties, ulong connectionId, Bounty ask, byte slot, int tileX, int tileY, CancellationToken ct = default)
    {
        return ask switch
        {
            Bounty.Accept => bounties.AcceptBountyAsync(connectionId, slot, tileX, tileY, ct),
            Bounty.Claim => bounties.ClaimBountyAsync(connectionId, slot, tileX, tileY, ct),
            Bounty.Abandon => bounties.AbandonBountyAsync(connectionId, slot, tileX, tileY, ct),
            Bounty.Query or _ => bounties.ListBountiesAsync(connectionId, ct),
        };
    }

    public static ValueTask<RiftStatusSnapshot> SubmitRiftCommandAsync(
        this WorldDirectory worlds, ulong connectionId, Rift ask, ulong npcNetworkId, byte tier)
    {
        return ask switch
        {
            Rift.Open => worlds.RiftRequests.OpenRiftAsync(connectionId, npcNetworkId, tier),
            Rift.Agree => worlds.RiftRequests.AnswerRiftAsync(connectionId, accept: true),
            Rift.Decline => worlds.RiftRequests.AnswerRiftAsync(connectionId, accept: false),
            Rift.Leave => worlds.RiftRequests.LeaveRiftAsync(connectionId),
            Rift.Query or _ => worlds.RiftRequests.ViewRiftAsync(connectionId, npcNetworkId),
        };
    }

    public static ValueTask<TowerStatusSnapshot> SubmitTowerCommandAsync(
        this WorldDirectory worlds, ulong connectionId, Tower ask, ulong npcNetworkId, ushort floor)
    {
        return ask switch
        {
            Tower.Enter => worlds.TowerRequests.EnterTowerAsync(connectionId, npcNetworkId, floor),
            Tower.Leave => worlds.TowerRequests.LeaveTowerAsync(connectionId),
            Tower.Claim => worlds.TowerRequests.ClaimTowerRewardAsync(connectionId, npcNetworkId),
            Tower.Next => worlds.TowerRequests.StartNextTowerFloorAsync(connectionId),
            Tower.Query or _ => worlds.TowerRequests.ViewTowerAsync(connectionId, npcNetworkId),
        };
    }

    public static ValueTask<WaystoneListOutcome> SubmitWaystoneCommandAsync(
        this WorldDirectory worlds, ulong connectionId, Waystone ask, int tileX, int tileY, string name) => ask == Waystone.Rename
            ? worlds.Travel.RenameWaystoneAsync(connectionId, tileX, tileY, name)
            : worlds.Travel.ListWaystonesAsync(connectionId, tileX, tileY);

    public static ValueTask<WorldMutationOutcome> SubmitTradeCommandAsync(
        this IWorldPlayerTradeService trades, ulong connectionId, uint sessionId, PlayerTradeAction action, uint revision) => action switch
        {
            PlayerTradeAction.Lock => trades.SubmitTradeLockAsync(connectionId, sessionId, revision),
            PlayerTradeAction.Unlock => trades.SubmitTradeUnlockAsync(connectionId, sessionId),
            PlayerTradeAction.Confirm => trades.SubmitTradeConfirmAsync(connectionId, sessionId, revision),
            PlayerTradeAction.Cancel => trades.SubmitTradeCancelAsync(connectionId, sessionId),
            _ => throw new ArgumentOutOfRangeException(nameof(action)),
        };

    public static ValueTask CommandAsync(this AuctionService auction, ulong connectionId, AuctionRequestKind ask, long id, long price) => ask switch
    {
        AuctionRequestKind.Buy => auction.BuyAsync(connectionId, id, price),
        AuctionRequestKind.Cancel => auction.CancelAsync(connectionId, id),
        AuctionRequestKind.Claim => auction.ClaimAsync(connectionId, id),
        AuctionRequestKind.Query or AuctionRequestKind.Create or _ => throw new ArgumentOutOfRangeException(nameof(ask)),
    };

    public static ValueTask CommandAsync(this MailService mail, ulong connectionId, MailRequestKind ask, long id) => ask switch
    {
        MailRequestKind.Claim => mail.ClaimAsync(connectionId, id),
        MailRequestKind.Delete => mail.DeleteAsync(connectionId, id),
        MailRequestKind.Read => mail.MarkReadAsync(connectionId, id),
        MailRequestKind.Query or MailRequestKind.Send or MailRequestKind.Arrived or _ => throw new ArgumentOutOfRangeException(nameof(ask)),
    };

    public static ValueTask<WaystoneListOutcome> SubmitWaystoneCommandAsync(
        this IWorldTravelService travel, ulong connectionId, Waystone ask, int tileX, int tileY, string name)
    {
        return ask == Waystone.Rename
            ? travel.RenameWaystoneAsync(connectionId, tileX, tileY, name)
            : travel.ListWaystonesAsync(connectionId, tileX, tileY);
    }

    public static OpStatus TryTreasureAction(this AuthoritativeWorld world, ulong connectionId, Treasure ask) => ask == Treasure.GiveUp
        ? world.Features.TreasureRequests.TryGiveUp(connectionId)
        : world.Features.TreasureRequests.TryDig(connectionId);
}
