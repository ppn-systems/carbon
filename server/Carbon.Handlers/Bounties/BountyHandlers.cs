// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Session;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Commerce;
using Carbon.Contracts.Adventures;
using Carbon.Contracts.Adventures.Bounties;
using Carbon.Contracts.Adventures.Bounties.C2S;
using Carbon.Contracts.Adventures.Bounties.S2C;
using Carbon.Contracts.Common;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Security;
using Nalix.Codec.Pooling;

namespace Carbon.Handlers.Bounties;

/// <summary>Daily bounty board (ADR-077).</summary>
/// <remarks>
/// Handles query, accept, claim, and abandon requests and pushes BountyBoardReply.
/// </remarks>
[PacketHandler("Carbon.Bounties")]
public sealed class BountyHandlers
{
    private readonly IConnectionPort<IWorldBountyService> _bounties;
    private readonly ISessionTransportRegistry _transports;

    /// <summary>Initializes a new instance of the <see cref="BountyHandlers"/> class.</summary>
    public BountyHandlers(IConnectionPort<IWorldBountyService> bounties, ISessionTransportRegistry transports)
    {
        _bounties = bounties ?? throw new ArgumentNullException(nameof(bounties));
        _transports = transports ?? throw new ArgumentNullException(nameof(transports));
    }

    /// <summary>Opcode <c>0x6000</c>. Queries, accepts, claims, or abandons a daily bounty contract (ADR-077).</summary>
    [PacketOpcode(AdventureOpCode.BountyBoardAction)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(20, 10)]
    public async ValueTask HandleBountyBoardActionAsync(IPacketContext<BountyBoardAction> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        IPacketSender sender = context.Sender;
        CancellationToken ct = context.CancellationToken;
        ulong connectionId = _transports.ResolveLogicalConnectionId(context.Connection);
        BountyActionKind action = context.Packet.Action;
        byte slotIndex = context.Packet.SlotIndex;
        int tileX = context.Packet.TileX;
        int tileY = context.Packet.TileY;

        WorldBountyOutcome outcome = await _bounties.Resolve(connectionId).SubmitBountyActionAsync(connectionId, action, slotIndex, tileX, tileY, ct)
            .ConfigureAwait(false);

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

        int count = entries.Length;
        if (count == 0)
        {
            pkt.SlotIndices = [];
            pkt.ObjectiveKinds = [];
            pkt.SlotStates = [];
            pkt.TargetIds = [];
            pkt.RequiredCounts = [];
            pkt.CurrentCounts = [];
            pkt.RewardGolds = [];
            pkt.RewardPotentials = [];
            pkt.RewardItemIds = [];
            pkt.RewardItemCounts = [];
            pkt.RewardDiamonds = [];
        }
        else
        {
            byte[] slotIndices = pkt.SlotIndices.Length == count ? pkt.SlotIndices : (pkt.SlotIndices = new byte[count]);
            byte[] objectiveKinds = pkt.ObjectiveKinds.Length == count ? pkt.ObjectiveKinds : (pkt.ObjectiveKinds = new byte[count]);
            byte[] slotStates = pkt.SlotStates.Length == count ? pkt.SlotStates : (pkt.SlotStates = new byte[count]);
            ushort[] targetIds = pkt.TargetIds.Length == count ? pkt.TargetIds : (pkt.TargetIds = new ushort[count]);
            ushort[] requiredCounts = pkt.RequiredCounts.Length == count ? pkt.RequiredCounts : (pkt.RequiredCounts = new ushort[count]);
            ushort[] currentCounts = pkt.CurrentCounts.Length == count ? pkt.CurrentCounts : (pkt.CurrentCounts = new ushort[count]);
            int[] rewardGolds = pkt.RewardGolds.Length == count ? pkt.RewardGolds : (pkt.RewardGolds = new int[count]);
            ulong[] rewardPotentials = pkt.RewardPotentials.Length == count ? pkt.RewardPotentials : (pkt.RewardPotentials = new ulong[count]);
            ushort[] rewardItemIds = pkt.RewardItemIds.Length == count ? pkt.RewardItemIds : (pkt.RewardItemIds = new ushort[count]);
            ushort[] rewardItemCounts = pkt.RewardItemCounts.Length == count ? pkt.RewardItemCounts : (pkt.RewardItemCounts = new ushort[count]);
            int[] rewardDiamonds = pkt.RewardDiamonds.Length == count ? pkt.RewardDiamonds : (pkt.RewardDiamonds = new int[count]);

            for (int i = 0; i < count; i++)
            {
                BountyContractEntry e = entries[i];
                slotIndices[i] = e.SlotIndex;
                objectiveKinds[i] = (byte)e.ObjectiveKind;
                slotStates[i] = (byte)e.State;
                targetIds[i] = e.TargetId;
                requiredCounts[i] = e.RequiredCount;
                currentCounts[i] = e.CurrentCount;
                rewardGolds[i] = e.RewardGold;
                rewardPotentials[i] = e.RewardPotential;
                rewardItemIds[i] = e.RewardItemId;
                rewardItemCounts[i] = e.RewardItemCount;
                rewardDiamonds[i] = e.RewardDiamonds;
            }
        }

        await sender.ReplyAsync(pkt, ct).ConfigureAwait(false);
    }
}
