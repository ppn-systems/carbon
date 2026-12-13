// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.World.Commerce;
using Carbon.Contracts.Common;
using Carbon.Contracts.Items;
using Carbon.Contracts.Items.C2S;
using Carbon.Contracts.Items.S2C;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Security;
using Nalix.Codec.Extensions;
using Nalix.Codec.Pooling;

namespace Carbon.Handlers.Items;

// Daily bounty board (ADR-077). Handles query, accept, claim, and abandon requests and pushes BountyStatusSync.
public sealed partial class ItemHandlers
{
    /// <summary>Opcode <c>0x40E0</c>. Queries, accepts, claims, or abandons a daily bounty contract (ADR-077).</summary>
    [PacketOpcode(ItemOpCode.BountyAction)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(20, 10)]
    public async ValueTask HandleBountyActionAsync(IPacketContext<BountyBoardAction> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        IPacketSender sender = context.Sender;
        CancellationToken ct = context.CancellationToken;
        ulong connectionId = _transports.ResolveLogicalConnectionId(context.Connection);
        BountyActionKind action = context.Packet.Action;
        byte slotIndex = context.Packet.SlotIndex;
        int tileX = context.Packet.TileX;
        int tileY = context.Packet.TileY;

        WorldBountyOutcome outcome = await _world.Bounties
            .SubmitBountyActionAsync(connectionId, action, slotIndex, tileX, tileY, ct)
            .ConfigureAwait(false);

        await SendBountyStatusAsync(sender, outcome.Status, outcome.DayNumber, outcome.Entries, ct).ConfigureAwait(false);
    }

    private static ValueTask SendBountyStatusAsync(
        IPacketSender sender,
        OpStatus status,
        int dayNumber,
        BountyContractEntry[] entries,
        CancellationToken ct)
    {
        PacketScope<BountyStatusSync> lease = PacketFactory<BountyStatusSync>.Acquire();
        try
        {
            BountyStatusSync pkt = lease.Value;
            pkt.Status = status;
            pkt.DayNumber = dayNumber;

            int count = entries.Length;
            byte[] slotIndices = new byte[count];
            byte[] objectiveKinds = new byte[count];
            byte[] slotStates = new byte[count];
            ushort[] targetIds = new ushort[count];
            ushort[] requiredCounts = new ushort[count];
            ushort[] currentCounts = new ushort[count];
            int[] rewardGolds = new int[count];
            int[] rewardXps = new int[count];
            ushort[] rewardItemIds = new ushort[count];
            ushort[] rewardItemCounts = new ushort[count];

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
                rewardXps[i] = e.RewardXp;
                rewardItemIds[i] = e.RewardItemId;
                rewardItemCounts[i] = e.RewardItemCount;
            }

            pkt.SlotIndices = slotIndices;
            pkt.ObjectiveKinds = objectiveKinds;
            pkt.SlotStates = slotStates;
            pkt.TargetIds = targetIds;
            pkt.RequiredCounts = requiredCounts;
            pkt.CurrentCounts = currentCounts;
            pkt.RewardGolds = rewardGolds;
            pkt.RewardXps = rewardXps;
            pkt.RewardItemIds = rewardItemIds;
            pkt.RewardItemCounts = rewardItemCounts;

            return sender.ReplyAsync(pkt, ct).DisposeOnCompletionAsync(lease);
        }
        catch
        {
            lease.Dispose();
            throw;
        }
    }
}
