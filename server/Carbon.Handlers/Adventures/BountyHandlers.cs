// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Session;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Commerce;
using Carbon.Abstractions.World.Commerce.Trading;
using Carbon.Contracts.Adventures;
using Carbon.Contracts.Adventures.Bounties;
using Carbon.Contracts.Adventures.Bounties.C2S;
using Carbon.Contracts.Adventures.Bounties.S2C;
using Carbon.Contracts.Common;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Security;
using Nalix.Codec.Pooling;

namespace Carbon.Handlers.Adventures;

/// <summary>Daily bounty board (ADR-077).</summary>
/// <remarks>
/// Handles query, accept, claim, and abandon requests and pushes BountyBoardReply.
/// </remarks>
[PacketHandler("Carbon.Bounties")]
public sealed class BountyHandlers
{
    private const string Budget = "adventures:bounties";

    private readonly IConnectionPort<IWorldBountyService> _bounties;
    private readonly ISessionTransportRegistry _transports;

    /// <summary>Initializes a new instance of the <see cref="BountyHandlers"/> class.</summary>
    public BountyHandlers(IConnectionPort<IWorldBountyService> bounties, ISessionTransportRegistry transports)
    {
        _bounties = bounties ?? throw new ArgumentNullException(nameof(bounties));
        _transports = transports ?? throw new ArgumentNullException(nameof(transports));
    }

    /// <summary>Answers with the daily board (ADR-077).</summary>
    [PacketOpcode(AdventureOpCode.ListBounties)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(20, 10, PolicyId = Budget)]
    public ValueTask HandleListBountiesAsync(IPacketContext<ListBounties> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        ulong connectionId = _transports.ResolveLogicalConnectionId(context.Connection);
        CancellationToken ct = context.CancellationToken;
        return ReplyAsync(context.Sender, _bounties.Resolve(connectionId).ListBountiesAsync(connectionId, ct), ct);
    }

    /// <summary>Accepts a contract.</summary>
    [PacketOpcode(AdventureOpCode.AcceptBounty)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(20, 10, PolicyId = Budget)]
    public ValueTask HandleAcceptBountyAsync(IPacketContext<AcceptBounty> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        ulong connectionId = _transports.ResolveLogicalConnectionId(context.Connection);
        CancellationToken ct = context.CancellationToken;
        AcceptBounty packet = context.Packet;
        return ReplyAsync(context.Sender, _bounties.Resolve(connectionId).AcceptBountyAsync(connectionId, packet.SlotIndex, packet.TileX, packet.TileY, ct), ct);
    }

    /// <summary>Claims the pay of a contract.</summary>
    [PacketOpcode(AdventureOpCode.ClaimBounty)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(20, 10, PolicyId = Budget)]
    public ValueTask HandleClaimBountyAsync(IPacketContext<ClaimBounty> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        ulong connectionId = _transports.ResolveLogicalConnectionId(context.Connection);
        CancellationToken ct = context.CancellationToken;
        ClaimBounty packet = context.Packet;
        return ReplyAsync(context.Sender, _bounties.Resolve(connectionId).ClaimBountyAsync(connectionId, packet.SlotIndex, packet.TileX, packet.TileY, ct), ct);
    }

    /// <summary>Gives a contract up.</summary>
    [PacketOpcode(AdventureOpCode.AbandonBounty)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(20, 10, PolicyId = Budget)]
    public ValueTask HandleAbandonBountyAsync(IPacketContext<AbandonBounty> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        ulong connectionId = _transports.ResolveLogicalConnectionId(context.Connection);
        CancellationToken ct = context.CancellationToken;
        AbandonBounty packet = context.Packet;
        return ReplyAsync(context.Sender, _bounties.Resolve(connectionId).AbandonBountyAsync(connectionId, packet.SlotIndex, packet.TileX, packet.TileY, ct), ct);
    }

    private static async ValueTask ReplyAsync(IPacketSender sender, ValueTask<WorldBountyOutcome> asked, CancellationToken ct)
    {
        WorldBountyOutcome outcome = await asked.ConfigureAwait(false);
        await SendBountyStatusAsync(sender, outcome.Status, outcome.DayNumber, outcome.Entries, outcome.DailyTurnsUsed, outcome.MaxDailyTurns, ct).ConfigureAwait(false);
    }

    private static async ValueTask SendBountyStatusAsync(
        IPacketSender sender,
        OpStatus status,
        int dayNumber,
        BountyContractEntry[] entries,
        byte dailyTurnsUsed,
        byte maxDailyTurns,
        CancellationToken ct)
    {
        using PacketScope<BountyBoardReply> lease = PacketFactory<BountyBoardReply>.Acquire();
        BountyBoardReply pkt = lease.Value;
        pkt.Status = status;
        pkt.DayNumber = dayNumber;
        pkt.DailyTurnsUsed = dailyTurnsUsed;
        pkt.MaxDailyTurns = maxDailyTurns;

        BountyContractWire[] rows = pkt.Contracts.Length == entries.Length ? pkt.Contracts : (pkt.Contracts = new BountyContractWire[entries.Length]);
        for (int i = 0; i < rows.Length; i++)
        {
            rows[i] = Row(entries[i]);
        }

        await sender.ReplyAsync(pkt, ct).ConfigureAwait(false);
    }

    private static BountyContractWire Row(in BountyContractEntry entry) => new()
    {
        SlotIndex = entry.SlotIndex,
        ObjectiveKind = entry.ObjectiveKind,
        State = entry.State,
        TargetId = entry.TargetId,
        RequiredCount = entry.RequiredCount,
        CurrentCount = entry.CurrentCount,
        RewardGold = entry.RewardGold,
        RewardPotential = entry.RewardPotential,
        RewardItemId = entry.RewardItemId,
        RewardItemCount = entry.RewardItemCount,
        RewardDiamonds = entry.RewardDiamonds,
    };
}
