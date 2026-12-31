// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Diagnostics.CodeAnalysis;
using System.Threading;
using Carbon.Contracts.Adventures.Bounties;
using Carbon.Contracts.Adventures.Bounties.C2S;
using Carbon.Contracts.Adventures.Bounties.S2C;
using Carbon.Contracts.Common;
using Carbon.Contracts.Social.Notices;
using Carbon.Contracts.Social.Notices.S2C;
using Carbon.Desktop.Abstractions.World.Activities.Runs;
using Carbon.Desktop.Networking.Core;
using Carbon.Desktop.Networking.Core.Transport;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Codec.DataFrames;
using Nalix.SDK.Transport;
using Nalix.SDK.Transport.Extensions;

namespace Carbon.Desktop.Networking.Activities;

/// <summary>
/// Daily bounty board client session (ADR-077): sends the board's requests and stores the latest
/// <see cref="BountyBoardReply"/> snapshot, with the reason when it refused. A <see cref="SystemNoticeKind.WalletFull"/>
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
    public bool TryQuery() => this.Send<ListBounties>(static _ => { }, changes: false);

    public bool TryAccept(byte slotIndex, int tileX = 0, int tileY = 0) =>
        this.Send<AcceptBounty>(p => (p.SlotIndex, p.TileX, p.TileY) = (slotIndex, tileX, tileY), changes: true);

    public bool TryClaim(byte slotIndex, int tileX = 0, int tileY = 0) =>
        this.Send<ClaimBounty>(p => (p.SlotIndex, p.TileX, p.TileY) = (slotIndex, tileX, tileY), changes: true);

    public bool TryAbandon(byte slotIndex, int tileX = 0, int tileY = 0) =>
        this.Send<AbandonBounty>(p => (p.SlotIndex, p.TileX, p.TileY) = (slotIndex, tileX, tileY), changes: true);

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
    public void OnNotice(SystemNoticeEvent pkt)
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

    /// <summary>Applies an incoming <see cref="BountyBoardReply"/> packet (network thread).</summary>
    public void OnStatus(BountyBoardReply pkt)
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
        if (pkt.Status != OpStatus.Ok && pkt.Contracts.Length == 0)
        {
            Volatile.Write(ref _snapshot, new Snapshot(this.Board with { Refusal = refusal }));
            return;
        }

        BountyContractView[] views = new BountyContractView[pkt.Contracts.Length];
        for (int i = 0; i < views.Length; i++)
        {
            BountyContractWire row = pkt.Contracts[i];
            views[i] = new BountyContractView(
                row.SlotIndex,
                row.ObjectiveKind,
                row.State,
                row.TargetId,
                row.RequiredCount,
                row.CurrentCount,
                row.RewardGold,
                row.RewardPotential,
                row.RewardItemId,
                row.RewardItemCount,
                row.RewardDiamonds);
        }

        byte maxTurns = pkt.MaxDailyTurns > 0 ? pkt.MaxDailyTurns : BountyTierCatalog.MaxDailyTurns;
        Volatile.Write(ref _snapshot, new Snapshot(new BountyBoardView(pkt.DayNumber, views, pkt.DailyTurnsUsed, maxTurns, Refusal: refusal)));
    }

    private bool Send<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TPacket>(Action<TPacket> fill, bool changes)
        where TPacket : PacketBase<TPacket>, IPacketStaticOpcode, new()
    {
        if (this.Connected() is not TcpSession session)
        {
            return false;
        }

        // A board request may cross a change's answer; only a change starts a new question about the wallet.
        if (changes)
        {
            _walletFull = false;
        }

        _ = PacketOutbox.SendAsync<TPacket>(session, fill);
        return true;
    }

    private TcpSession? Connected() => _outbox.Ready is { IsConnected: true } session ? session : null;

    private sealed record Snapshot(BountyBoardView View);

    /// <inheritdoc/>
    public override void Subscribe(TcpSession tcp, CompositeSubscription subscriptions)
    {
        subscriptions.Add(tcp.On<BountyBoardReply>(this.OnStatus));
        subscriptions.Add(tcp.On<SystemNoticeEvent>(this.OnNotice));
    }
}
