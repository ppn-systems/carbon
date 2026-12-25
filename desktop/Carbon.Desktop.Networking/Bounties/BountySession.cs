// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Contracts.Common;
using Carbon.Contracts.Items;
using Carbon.Contracts.Items.C2S;
using Carbon.Contracts.Items.S2C;
using Carbon.Contracts.Social;
using Carbon.Contracts.Social.S2C;
using Carbon.Desktop.Abstractions.World.Bounties;
using Carbon.Desktop.Networking.Session;
using Nalix.Codec.Pooling;
using Nalix.SDK.Transport;
using Nalix.SDK.Transport.Extensions;

namespace Carbon.Desktop.Networking.Bounties;

/// <summary>
/// Daily bounty board client session (ADR-077): sends <see cref="BountyBoardAction"/> requests and stores the latest
/// <see cref="BountyStatusSync"/> snapshot, with the reason when it refused. A <see cref="SystemNoticeKind.WalletFull"/>
/// line, before or after the answer, says that a refusal was about room for the money.
/// </summary>
/// <param name="outbox">Where it sends from.</param>
/// <param name="clock">The day and hour the boards go by.</param>
internal sealed class BountySession(PacketOutbox outbox, BountyClock clock) : SessionFeature, IBountySession
{
    private readonly PacketOutbox _outbox = outbox ?? throw new ArgumentNullException(nameof(outbox));
    private readonly BountyClock _clock = clock ?? throw new ArgumentNullException(nameof(clock));
    private Snapshot _snapshot = new(BountyBoardView.Empty);
    private volatile bool _walletFull;

    /// <summary>Gets the latest cached daily bounty board snapshot.</summary>
    public int? ClockDay => _clock.Day;

    /// <inheritdoc/>
    public float? ClockHour => _clock.Hour;

    /// <inheritdoc/>
    public BountyBoardView Board => Volatile.Read(ref _snapshot).View;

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
    public void Reset()
    {
        _walletFull = false;
        Volatile.Write(ref _snapshot, new Snapshot(BountyBoardView.Empty));
    }

    /// <summary>Follows the line that names what does not fit in the wallet (network thread).</summary>
    public void OnNotice(SystemNotice pkt)
    {
        ArgumentNullException.ThrowIfNull(pkt);
        if (pkt.Kind != SystemNoticeKind.WalletFull)
        {
            return;
        }

        _walletFull = true;
        BountyBoardView view = this.Board;
        if (view.Refusal == BountyRefusal.NotPossible)
        {
            Volatile.Write(ref _snapshot, new Snapshot(view with { Refusal = BountyRefusal.NoRoom }));
        }
    }

    /// <summary>Applies an incoming <see cref="BountyStatusSync"/> packet (network thread).</summary>
    public void OnStatus(BountyStatusSync pkt)
    {
        ArgumentNullException.ThrowIfNull(pkt);
        BountyRefusal refusal = pkt.Status switch
        {
            OpStatus.Ok => BountyRefusal.None,
            OpStatus.OutOfRange => BountyRefusal.TooFar,
            OpStatus.Conflict when _walletFull => BountyRefusal.NoRoom,
            OpStatus.Forbidden or OpStatus.NotFound or OpStatus.Invalid or OpStatus.Conflict or OpStatus.RateLimited or
            OpStatus.EnhancementFailed or OpStatus.InventoryFull or _ => BountyRefusal.NotPossible,
        };
        if (pkt.Status != OpStatus.Ok && pkt.SlotIndices.Length == 0)
        {
            Volatile.Write(ref _snapshot, new Snapshot(this.Board with { Refusal = refusal }));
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
        Volatile.Write(ref _snapshot, new Snapshot(new BountyBoardView(pkt.DayNumber, views, pkt.DailyTurnsUsed, maxTurns, Refusal: refusal)));
    }

    private bool SendAction(BountyActionKind action, byte slotIndex, int tileX, int tileY)
    {
        if (this.Connected() is not TcpSession session)
        {
            return false;
        }

        // A board request may cross a change's answer; only a change starts a new question about the wallet.
        if (action != BountyActionKind.Query)
        {
            _walletFull = false;
        }

        _ = SendActionAsync(session, action, slotIndex, tileX, tileY);
        return true;
    }

    private TcpSession? Connected() => _outbox.Ready is { IsConnected: true } session ? session : null;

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

    /// <inheritdoc/>
    public override void Subscribe(TcpSession tcp, CompositeSubscription subscriptions)
    {
        subscriptions.Add(tcp.On<BountyStatusSync>(this.OnStatus));
        subscriptions.Add(tcp.On<SystemNotice>(this.OnNotice));
    }

    /// <inheritdoc/>
    public override void OnConnectionLost() => this.Reset();

    /// <inheritdoc/>
    public override void OnWorldLeft() => this.Reset();
}
