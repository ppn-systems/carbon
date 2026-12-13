// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Contracts.Common;
using Carbon.Contracts.Items;
using Carbon.Contracts.Items.C2S;
using Carbon.Contracts.Items.S2C;
using Carbon.Desktop.Abstractions.World.Bounties;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Codec.DataFrames;
using Nalix.Codec.Pooling;
using Nalix.SDK.Transport;

namespace Carbon.Desktop.Networking.Session;

/// <summary>
/// Daily bounty board client session (ADR-077): sends <see cref="BountyBoardAction"/> requests and stores the latest
/// <see cref="BountyStatusSync"/> snapshot.
/// </summary>
/// <param name="tcp">Gets the TCP session while the world session is ready, else <see langword="null"/>.</param>
public sealed class BountySession(Func<TcpSession?> tcp) : IWorldBountyView
{
    private readonly Func<TcpSession?> _tcp = tcp ?? throw new ArgumentNullException(nameof(tcp));
    private Snapshot _snapshot = new(0, []);

    /// <inheritdoc/>
    public int DayNumber => Volatile.Read(ref _snapshot).DayNumber;

    /// <inheritdoc/>
    public IReadOnlyList<BountyContractView> Contracts => Volatile.Read(ref _snapshot).Contracts;

    /// <inheritdoc/>
    public bool TryQuery(int tileX = 0, int tileY = 0) =>
        this.SendAction(BountyActionKind.Query, 0, tileX, tileY);

    /// <inheritdoc/>
    public bool TryAccept(byte slotIndex, int tileX = 0, int tileY = 0) =>
        this.SendAction(BountyActionKind.Accept, slotIndex, tileX, tileY);

    /// <inheritdoc/>
    public bool TryClaim(byte slotIndex, int tileX = 0, int tileY = 0) =>
        this.SendAction(BountyActionKind.Claim, slotIndex, tileX, tileY);

    /// <inheritdoc/>
    public bool TryAbandon(byte slotIndex, int tileX = 0, int tileY = 0) =>
        this.SendAction(BountyActionKind.Abandon, slotIndex, tileX, tileY);

    /// <summary>Applies an incoming <see cref="BountyStatusSync"/> packet (network thread).</summary>
    public void OnStatus(BountyStatusSync pkt)
    {
        ArgumentNullException.ThrowIfNull(pkt);
        if (pkt.Status != OpStatus.Ok && pkt.SlotIndices.Length == 0)
        {
            return;
        }

        int count = pkt.SlotIndices.Length;
        BountyContractView[] views = new BountyContractView[count];
        for (int i = 0; i < count; i++)
        {
            BountyObjectiveKind kind = i < pkt.ObjectiveKinds.Length ? (BountyObjectiveKind)pkt.ObjectiveKinds[i] : BountyObjectiveKind.None;
            BountySlotState state = i < pkt.SlotStates.Length ? (BountySlotState)pkt.SlotStates[i] : BountySlotState.Available;
            ushort targetId = i < pkt.TargetIds.Length ? pkt.TargetIds[i] : (ushort)0;
            ushort required = i < pkt.RequiredCounts.Length ? pkt.RequiredCounts[i] : (ushort)0;
            ushort current = i < pkt.CurrentCounts.Length ? pkt.CurrentCounts[i] : (ushort)0;
            int gold = i < pkt.RewardGolds.Length ? pkt.RewardGolds[i] : 0;
            int xp = i < pkt.RewardXps.Length ? pkt.RewardXps[i] : 0;
            ushort itemId = i < pkt.RewardItemIds.Length ? pkt.RewardItemIds[i] : (ushort)0;
            ushort itemCount = i < pkt.RewardItemCounts.Length ? pkt.RewardItemCounts[i] : (ushort)0;

            views[i] = new BountyContractView(
                pkt.SlotIndices[i],
                kind,
                state,
                targetId,
                required,
                current,
                gold,
                xp,
                itemId,
                itemCount);
        }

        Volatile.Write(ref _snapshot, new Snapshot(pkt.DayNumber, views));
    }

    private bool SendAction(BountyActionKind action, byte slotIndex, int tileX, int tileY)
    {
        if (this.Connected() is not TcpSession session)
        {
            return false;
        }

        _ = SendAsync<BountyBoardAction>(session, p =>
        {
            p.Action = action;
            p.SlotIndex = slotIndex;
            p.TileX = tileX;
            p.TileY = tileY;
        });
        return true;
    }

    private TcpSession? Connected() => _tcp() is { IsConnected: true } session ? session : null;

    private static async Task SendAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TPacket>(TcpSession session, Action<TPacket> populate)
        where TPacket : PacketBase<TPacket>, IPacketStaticOpcode, new()
    {
        try
        {
            using PacketScope<TPacket> lease = PacketFactory<TPacket>.Acquire();
            populate(lease.Value);
            await session.SendAsync(lease.Value, session.State.EncryptionEnabled, CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
        }
    }

    private sealed record Snapshot(int DayNumber, BountyContractView[] Contracts);
}
