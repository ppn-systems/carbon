// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Contracts.Common;
using Carbon.Contracts.Items;
using Carbon.Contracts.Items.C2S;
using Carbon.Contracts.Items.S2C;
using Carbon.Desktop.Abstractions.World.Bounties;
using Nalix.Codec.Pooling;
using Nalix.SDK.Transport;

namespace Carbon.Desktop.Networking.Bounties;

/// <summary>
/// Daily bounty board client session (ADR-077): sends <see cref="BountyBoardAction"/> requests and stores the latest
/// <see cref="BountyStatusSync"/> snapshot.
/// </summary>
/// <param name="tcp">Gets the TCP session while the world session is ready, else <see langword="null"/>.</param>
public sealed class BountySession(Func<TcpSession?> tcp) : IBountySession
{
    private readonly Func<TcpSession?> _tcp = tcp ?? throw new ArgumentNullException(nameof(tcp));
    private Snapshot _snapshot = new(BountyBoardView.Empty);

    /// <summary>Gets the latest cached daily bounty board snapshot.</summary>
    public BountyBoardView CurrentView => Volatile.Read(ref _snapshot).View;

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

    /// <inheritdoc/>
    public void AskAbandon(byte? slotIndex)
    {
        Snapshot current = Volatile.Read(ref _snapshot);
        if (current.View.PendingAbandonSlot != slotIndex)
        {
            // A status that arrived meanwhile wins: the player is then looking at another board.
            _ = Interlocked.CompareExchange(ref _snapshot, new Snapshot(current.View with { PendingAbandonSlot = slotIndex }), current);
        }
    }

    /// <summary>Forgets the character's board.</summary>
    public void Reset() => Volatile.Write(ref _snapshot, new Snapshot(BountyBoardView.Empty));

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
            ulong potential = i < pkt.RewardPotentials.Length ? pkt.RewardPotentials[i] : 0UL;
            ushort itemId = i < pkt.RewardItemIds.Length ? pkt.RewardItemIds[i] : (ushort)0;
            ushort itemCount = i < pkt.RewardItemCounts.Length ? pkt.RewardItemCounts[i] : (ushort)0;
            int diamonds = i < pkt.RewardDiamonds.Length ? pkt.RewardDiamonds[i] : 0;

            views[i] = new BountyContractView(
                pkt.SlotIndices[i],
                kind,
                state,
                targetId,
                required,
                current,
                gold,
                potential,
                itemId,
                itemCount,
                diamonds);
        }

        byte maxTurns = pkt.MaxDailyTurns > 0 ? pkt.MaxDailyTurns : BountyTierCatalog.MaxDailyTurns;
        Volatile.Write(ref _snapshot, new Snapshot(new BountyBoardView(pkt.DayNumber, views, pkt.DailyTurnsUsed, maxTurns)));
    }

    private bool SendAction(BountyActionKind action, byte slotIndex, int tileX, int tileY)
    {
        if (this.Connected() is not TcpSession session)
        {
            return false;
        }

        _ = SendActionAsync(session, action, slotIndex, tileX, tileY);
        return true;
    }

    private TcpSession? Connected() => _tcp() is { IsConnected: true } session ? session : null;

    private static async Task SendActionAsync(TcpSession session, BountyActionKind action, byte slotIndex, int tileX, int tileY)
    {
        try
        {
            using PacketScope<BountyBoardAction> lease = PacketFactory<BountyBoardAction>.Acquire();
            BountyBoardAction pkt = lease.Value;
            pkt.Action = action;
            pkt.SlotIndex = slotIndex;
            pkt.TileX = tileX;
            pkt.TileY = tileY;
            await session.SendAsync(pkt, session.State.EncryptionEnabled, CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
        }
    }

    private sealed record Snapshot(BountyBoardView View);
}
