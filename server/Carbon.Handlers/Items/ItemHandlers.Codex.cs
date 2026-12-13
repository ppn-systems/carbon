// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.World.Codex;
using Carbon.Contracts.Items;
using Carbon.Contracts.Items.C2S;
using Carbon.Contracts.Items.S2C;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Security;
using Nalix.Codec.Pooling;

namespace Carbon.Handlers.Items;

// Bestiary / Codex & Cosmetic Wardrobe (ADR-079).
public sealed partial class ItemHandlers
{
    /// <summary>Opcode <c>0x40E8</c>. Queries Codex state or equips/hides a cosmetic armor slot or title (ADR-079).</summary>
    [PacketOpcode(ItemOpCode.CodexAction)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(20, 10)]
    public async ValueTask HandleCodexActionAsync(IPacketContext<CodexAction> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        IPacketSender sender = context.Sender;
        CancellationToken ct = context.CancellationToken;
        ulong connectionId = _transports.ResolveLogicalConnectionId(context.Connection);
        CodexActionKind action = context.Packet.Action;
        byte slotIndex = context.Packet.SlotIndex;
        ushort targetId = context.Packet.TargetId;

        WorldCodexOutcome outcome = await _world.Codex
            .SubmitCodexActionAsync(connectionId, action, slotIndex, targetId, ct)
            .ConfigureAwait(false);

        await SendCodexStatusAsync(sender, outcome, ct).ConfigureAwait(false);
    }

    private static async ValueTask SendCodexStatusAsync(
        IPacketSender sender,
        WorldCodexOutcome outcome,
        CancellationToken ct)
    {
        using PacketScope<CodexStatusSync> lease = PacketFactory<CodexStatusSync>.Acquire();
        CodexStatusSync pkt = lease.Value;
        pkt.Status = outcome.Status;
        pkt.DiscoveredBiomeMask = outcome.DiscoveredBiomeMask;
        pkt.UnlockedTitleMask = outcome.UnlockedTitleMask;
        pkt.CosmeticHeadId = outcome.CosmeticHeadId;
        pkt.CosmeticChestId = outcome.CosmeticChestId;
        pkt.CosmeticLegsId = outcome.CosmeticLegsId;
        pkt.CosmeticFeetId = outcome.CosmeticFeetId;
        pkt.EquippedTitleId = outcome.EquippedTitleId;
        pkt.MonsterArchetypeIds = outcome.MonsterArchetypeIds;
        pkt.MonsterKillCounts = outcome.MonsterKillCounts;
        pkt.DiscoveredItemIds = outcome.DiscoveredItemIds;
        pkt.DropOwnerArchetypeIds = outcome.DropOwnerArchetypeIds;
        pkt.DropItemIds = outcome.DropItemIds;

        try
        {
            await sender.SendAsync(pkt, ct).ConfigureAwait(false);
        }
        finally
        {
            pkt.MonsterArchetypeIds = [];
            pkt.MonsterKillCounts = [];
            pkt.DiscoveredItemIds = [];
            pkt.DropOwnerArchetypeIds = [];
            pkt.DropItemIds = [];
        }
    }
}
