// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Social;
using Carbon.Abstractions.Chat;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Abstractions.World;
using Carbon.Application.World.Commands;
using Carbon.Application.World.Players;
using Carbon.Application.World.Replication;
using Carbon.Application.World.Replication.Messages;
using Carbon.Contracts.Common;
using Carbon.Contracts.Items;
using Carbon.Contracts.Items.S2C;
using Carbon.Economy.Currency;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Simulation.World;
using Microsoft.Extensions.Logging;
using Carbon.Abstractions.World.Commerce;

namespace Carbon.Application.World.PlayerTrade;

/// <summary>
/// Player-to-player trade on the server (ADR-059). Requests, answers, offers and button presses arrive through a queue
/// drained on the world tick (ADR-017), so every check and the swap itself run under the world lock, one command at a
/// time. Offers only name bag slots; the bags of both players are frozen while the trade is open (the inventory commands
/// are refused), and the swap re-checks every offered slot against the item that was offered, the gold against both
/// balances and caps, and the room in both bags, then moves everything at once or nothing at all.
/// </summary>
internal sealed class PlayerTradeService : IWorldPlayerTradeService
{
    /// <summary>Most item lines one side may offer.</summary>
    public const int MaxLines = Carbon.Contracts.Items.C2S.PlayerTradeOffer.MaxLines;

    /// <summary>Farthest two players may stand apart, in tiles, to request, accept, keep and finish a trade.</summary>
    public const float ReachTiles = 4f;

    /// <summary>Seconds a request waits for an answer.</summary>
    public const int RequestTimeoutSeconds = OfferLifetimes.TradeSeconds;

    /// <summary>Seconds between both offers locking and Confirm opening; any change restarts it.</summary>
    public const float ConfirmCountdownSeconds = 3f;

    /// <summary>A player who dealt or took a hit within this many seconds is in combat and cannot trade.</summary>
    public const float CombatWindowSeconds = 5f;

    /// <summary>Most requests one player may send per <see cref="RequestWindowSeconds"/>.</summary>
    public const int MaxRequestsPerWindow = 3;

    /// <summary>The request rate limit window.</summary>
    public const int RequestWindowSeconds = 60;

    /// <summary>Seconds a player must wait to ask again someone who declined them.</summary>
    public const int DeclineCooldownSeconds = 30;

    private readonly WorldCommandQueue _commands = new();
    private readonly Func<WorldCommand, WorldMutationOutcome> _execute;
    private readonly PlayerRegistry _players;
    private readonly WorldSimulation _simulation;
    private readonly float _tileSize;
    private readonly ushort _tickRate;
    private readonly Func<ulong> _tick;
    private readonly Func<ItemRules> _itemRules;
    private readonly OutboundTickBuffer _outbound;
    private readonly Action<PlayerState> _onTraded;
    private readonly ILogger _logger;
    private readonly Func<PlayerState, bool> _isHeld;
    private readonly Func<IChatBlockList?> _blocks;
    private readonly System.Collections.Concurrent.ConcurrentQueue<ChatOffer> _chatOffers = new();
    private readonly Dictionary<ulong, ActivePlayerTrade> _byConnection = new(8);
    private readonly Dictionary<ulong, ActivePlayerTrade> _pendingByTarget = new(8);
    private readonly List<ActivePlayerTrade> _sessions = new(8);
    private readonly List<ActivePlayerTrade> _closing = new(4);
    private readonly PlayerTradeResult[] _closingReasons = new PlayerTradeResult[16];
    private readonly Dictionary<Guid, RequestWindow> _requestWindows = new(8);
    private readonly Dictionary<(Guid From, Guid To), ulong> _declineUntil = new(4);
    private readonly List<(Guid From, Guid To)> _expiredCooldowns = new(4);
    private readonly List<(ushort SlotIndex, ItemSlot Slot)> _modified = new(16);
    private ItemSlot[] _beforeA = new ItemSlot[PlayerInventoryLayout.TotalCapacity];
    private ItemSlot[] _beforeB = new ItemSlot[PlayerInventoryLayout.TotalCapacity];
    private uint _nextId;

    /// <summary>Initializes a new instance of the <see cref="PlayerTradeService"/> class.</summary>
    /// <param name="players">Players in the world.</param>
    /// <param name="simulation">The simulation (player positions).</param>
    /// <param name="tileSize">Tile size in world units.</param>
    /// <param name="tickRate">World ticks per second.</param>
    /// <param name="tick">The current world tick.</param>
    /// <param name="itemRules">Current item rules (stack sizes).</param>
    /// <param name="outbound">Outbound tick buffer.</param>
    /// <param name="onTraded">Called for each player after a swap changed their bag and wallet (stats, saving, broadcast).</param>
    /// <param name="logger">Audit log.</param>
    /// <param name="isHeld">Whether a vault commit holds the player's saves (ADR-085).</param>
    /// <param name="blocks">The chat block lists, or <see langword="null"/> in a world without chat.</param>
    public PlayerTradeService(
        PlayerRegistry players,
        WorldSimulation simulation,
        float tileSize,
        ushort tickRate,
        Func<ulong> tick,
        Func<ItemRules> itemRules,
        OutboundTickBuffer outbound,
        Action<PlayerState> onTraded,
        ILogger logger,
        Func<PlayerState, bool> isHeld,
        Func<IChatBlockList?> blocks)
    {
        _players = players ?? throw new ArgumentNullException(nameof(players));
        _simulation = simulation ?? throw new ArgumentNullException(nameof(simulation));
        _tileSize = tileSize;
        _tickRate = tickRate == 0 ? (ushort)30 : tickRate;
        _tick = tick ?? throw new ArgumentNullException(nameof(tick));
        _itemRules = itemRules ?? throw new ArgumentNullException(nameof(itemRules));
        _outbound = outbound ?? throw new ArgumentNullException(nameof(outbound));
        _onTraded = onTraded ?? throw new ArgumentNullException(nameof(onTraded));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _isHeld = isHeld ?? throw new ArgumentNullException(nameof(isHeld));
        _blocks = blocks ?? throw new ArgumentNullException(nameof(blocks));
        _execute = this.Execute;
    }

    /// <summary>Gets the number of running trades and requests.</summary>
    internal int SessionCount => _sessions.Count;

    /// <summary>Test seam: runs between the item swap and the gold transfer (to change a balance after the checks).</summary>
    internal Action<PlayerState, PlayerState>? BeforeGoldTransferForTest { get; set; }

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitTradeRequestAsync(ulong connectionId, ulong targetNetworkId) =>
        _commands.SubmitTargetedAsync(WorldCommandKind.PlayerTradeRequest, connectionId, targetNetworkId, 0, 0, 0);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitTradeRespondAsync(ulong connectionId, ulong requesterNetworkId, bool accept) =>
        _commands.SubmitTargetedAsync(WorldCommandKind.PlayerTradeRespond, connectionId, requesterNetworkId, accept ? (ushort)1 : (ushort)0, 0, 0);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitTradeOfferAsync(ulong connectionId, uint sessionId, long gold, ushort[] bagSlots, ushort[] itemIds, ushort[] quantities) =>
        _commands.SubmitTargetedAsync(WorldCommandKind.PlayerTradeOffer, connectionId, sessionId, new OfferPayload(gold, bagSlots, itemIds, quantities));

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitTradeCommandAsync(ulong connectionId, uint sessionId, PlayerTradeAction action, uint revision) =>
        _commands.SubmitTargetedAsync(WorldCommandKind.PlayerTradeCommand, connectionId, sessionId, (byte)action, 0, unchecked((int)revision));

    /// <summary>
    /// ADR-059 D10: each trade request sent this tick also lands in the invited player's chat as an Accept/Decline line
    /// (ADR-058 D9). Runs after the dispatch, outside the world lock; the answer is queued like a click on the notice.
    /// </summary>
    public void MirrorRequestsInChat(ISystemNoticeService? notices)
    {
        while (this.TakeChatOffer(out PlayerTradeService.ChatOffer offer))
        {
            if (notices is null)
            {
                continue;
            }

            ulong target = offer.TargetConnectionId;
            ulong requester = offer.RequesterNetworkId;
            _ = notices.Offer(
                target,
                SystemNoticeKind.TradeInvite,
                TimeSpan.FromSeconds(PlayerTradeService.RequestTimeoutSeconds),
                accept => _ = this.SubmitTradeRespondAsync(target, requester, accept).AsTask(),
                offer.RequesterName);
        }
    }

    /// <summary>Takes the next trade request to mirror in chat (call outside the world lock, after the tick's dispatch).</summary>
    /// <param name="offer">The request.</param>
    /// <returns><see langword="true"/> when one was waiting.</returns>
    public bool TakeChatOffer(out ChatOffer offer) => _chatOffers.TryDequeue(out offer);

    /// <summary>Fails every queued request (world shutting down).</summary>
    public void FailPendingCommands() => _commands.FailAll(OpStatus.Conflict);

    /// <summary>Runs the queued trade requests. Call on the tick, under the world lock.</summary>
    public void DrainLocked() => _commands.Drain(_execute);

    /// <summary>
    /// Gets whether <paramref name="connectionId"/> is in an open trade, so its bag is frozen: moves, splits, sorts, drops,
    /// destroys, crafting, forging, repairs, enchants, trader sales and furnace transfers are refused (ADR-059).
    /// </summary>
    /// <param name="connectionId">A player connection.</param>
    /// <returns><see langword="true"/> while the player's bag is frozen.</returns>
    public bool IsBagFrozen(ulong connectionId) =>
        _byConnection.TryGetValue(connectionId, out ActivePlayerTrade? session) && session.IsRunning;

    /// <summary>Gets the trade <paramref name="connectionId"/> takes part in (test seam).</summary>
    /// <param name="connectionId">A player connection.</param>
    /// <param name="session">The trade.</param>
    /// <returns><see langword="true"/> when the player is in a trade or has sent a request.</returns>
    public bool TryGetSession(ulong connectionId, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out ActivePlayerTrade? session) =>
        _byConnection.TryGetValue(connectionId, out session) || _pendingByTarget.TryGetValue(connectionId, out session);

    /// <summary>Cancels the trade of a player leaving the world; nothing has moved yet, so nothing is lost. Call under the world lock.</summary>
    /// <param name="connectionId">The leaving player's connection.</param>
    public void RemovePlayerLocked(ulong connectionId)
    {
        // The request rate limit is kept by character, so logging off and back on does not reset it.
        if (this.TryGetSession(connectionId, out ActivePlayerTrade? session))
        {
            this.Close(session, PlayerTradeResult.Disconnected);
        }
    }

    /// <summary>
    /// Expires unanswered requests and cancels trades whose players walked apart, died or entered combat. Call on the
    /// tick, under the world lock. Allocation-free.
    /// </summary>
    public void TickLocked()
    {
        ulong now = _tick();
        if (_sessions.Count > 0)
        {
            _closing.Clear();
            for (int i = 0; i < _sessions.Count; i++)
            {
                ActivePlayerTrade session = _sessions[i];
                PlayerTradeResult reason = this.CheckRunning(session, now);
                if (reason != PlayerTradeResult.None)
                {
                    _closing.Add(session);
                    _closingReasons[_closing.Count - 1] = reason;
                }

                if (_closing.Count == _closingReasons.Length)
                {
                    break;
                }
            }

            for (int i = 0; i < _closing.Count; i++)
            {
                this.Close(_closing[i], _closingReasons[i]);
            }

            _closing.Clear();
        }

        if (now % (_tickRate * 60UL) == 0UL && (_declineUntil.Count > 0 || _requestWindows.Count > 0))
        {
            this.PruneCooldowns(now);
        }
    }

    /// <summary>Asks <paramref name="targetNetworkId"/> to trade (synchronous form for the tick and tests). Call under the world lock.</summary>
    /// <param name="connectionId">Requesting player connection.</param>
    /// <param name="targetNetworkId">Network id of the player to trade with.</param>
    /// <returns>The refusal, or <see cref="PlayerTradeResult.None"/> when the request was sent.</returns>
    public PlayerTradeResult RequestLocked(ulong connectionId, ulong targetNetworkId)
    {
        if (!_players.TryGetByConnection(connectionId, out PlayerState? requester))
        {
            return PlayerTradeResult.NotFound;
        }

        ulong now = _tick();
        _ = _players.TryGetByNetworkId(targetNetworkId, out PlayerState? target);
        PlayerTradeResult refusal = this.CheckRateLimit(requester, now);
        if (refusal == PlayerTradeResult.None)
        {
            refusal = target is null ? PlayerTradeResult.NotFound
                : ReferenceEquals(target, requester) ? PlayerTradeResult.Invalid
                : _byConnection.ContainsKey(connectionId) || _pendingByTarget.ContainsKey(connectionId) ? PlayerTradeResult.Busy
                : _byConnection.ContainsKey(target.Session.ConnectionId) || _pendingByTarget.ContainsKey(target.Session.ConnectionId) ? PlayerTradeResult.Busy
                // Neutral, as for parties: a blocked player is not told.
                : this.IsBlockedBetween(requester, target) ? PlayerTradeResult.Busy
                : _declineUntil.TryGetValue((requester.Session.CharacterId, target.Session.CharacterId), out ulong until) && now < until ? PlayerTradeResult.Cooldown
                : this.CheckPair(requester, target, now);
        }

        if (refusal != PlayerTradeResult.None)
        {
            this.QueueRefusal(connectionId, refusal, target);
            return refusal;
        }

        this.RecordRequest(requester, now);
        ActivePlayerTrade session = new(++_nextId == 0 ? ++_nextId : _nextId, connectionId, target!.Session.ConnectionId, now, (ulong)MathF.Ceiling(ConfirmCountdownSeconds * _tickRate));
        _sessions.Add(session);
        _byConnection[connectionId] = session;
        _pendingByTarget[target.Session.ConnectionId] = session;
        // The request is mirrored in the target's chat as an Accept/Decline system line (ADR-058 D9); sent after the tick,
        // outside the world lock (TakeChatOffer).
        _chatOffers.Enqueue(new ChatOffer(target.Session.ConnectionId, requester.Session.PlayerNetworkId, requester.Session.CharacterName));
        _outbound.Pending.PlayerTradeInvites.Add(new OutboundPlayerTradeInvite(
            target.Session.ConnectionId,
            new PlayerTradeInviteSnapshot(requester.Session.PlayerNetworkId, requester.Session.CharacterName, RequestTimeoutSeconds)));
        this.QueueStatus(session, 0, PlayerTradeResult.None);
        return PlayerTradeResult.None;
    }

    private bool IsBlockedBetween(PlayerState requester, PlayerState target) =>
        _blocks() is { } blocks &&
        (blocks.IsBlocking(target.Session.ConnectionId, requester.Session.CharacterName) ||
            blocks.IsBlocking(requester.Session.ConnectionId, target.Session.CharacterName));

    /// <summary>Accepts or declines a request (synchronous form for the tick and tests). Call under the world lock.</summary>
    /// <param name="connectionId">Answering player connection.</param>
    /// <param name="requesterNetworkId">Network id of the requesting player.</param>
    /// <param name="accept">Whether to accept.</param>
    /// <returns>The refusal, or <see cref="PlayerTradeResult.None"/> when the answer was taken.</returns>
    public PlayerTradeResult RespondLocked(ulong connectionId, ulong requesterNetworkId, bool accept)
    {
        if (!_pendingByTarget.TryGetValue(connectionId, out ActivePlayerTrade? session) ||
            !_players.TryGetByConnection(session.Requester, out PlayerState? requester) ||
            requester.Session.PlayerNetworkId != requesterNetworkId ||
            !_players.TryGetByConnection(connectionId, out PlayerState? target))
        {
            _ = _players.TryGetByNetworkId(requesterNetworkId, out PlayerState? named);
            this.QueueRefusal(connectionId, PlayerTradeResult.NotFound, named);
            return PlayerTradeResult.NotFound;
        }

        ulong now = _tick();
        if (!accept)
        {
            _declineUntil[(requester.Session.CharacterId, target.Session.CharacterId)] = now + ((ulong)DeclineCooldownSeconds * _tickRate);
            this.Close(session, PlayerTradeResult.Declined);
            return PlayerTradeResult.None;
        }

        PlayerTradeResult refusal = this.CheckPair(requester, target, now);
        if (refusal != PlayerTradeResult.None)
        {
            this.Close(session, refusal);
            return refusal;
        }

        _ = _pendingByTarget.Remove(connectionId);
        _byConnection[connectionId] = session;
        session.Accept();
        this.QueueStatus(session, 0, PlayerTradeResult.None);
        this.QueueStatus(session, 1, PlayerTradeResult.None);
        return PlayerTradeResult.None;
    }

    /// <summary>Replaces a player's whole offer (synchronous form for the tick and tests). Call under the world lock.</summary>
    /// <param name="connectionId">Offering player connection.</param>
    /// <param name="sessionId">The trade.</param>
    /// <param name="gold">Gold offered.</param>
    /// <param name="bagSlots">Bag slot per line.</param>
    /// <param name="itemIds">Expected item per line.</param>
    /// <param name="quantities">Units per line.</param>
    /// <returns>The refusal, or <see cref="PlayerTradeResult.None"/> when the offer was taken.</returns>
    public PlayerTradeResult OfferLocked(ulong connectionId, uint sessionId, long gold, ReadOnlySpan<ushort> bagSlots, ReadOnlySpan<ushort> itemIds, ReadOnlySpan<ushort> quantities)
    {
        if (!this.TryResolveOpen(connectionId, sessionId, out ActivePlayerTrade? session, out int side, out PlayerState? state))
        {
            return PlayerTradeResult.NotFound;
        }

        int count = bagSlots.Length;
        if (count > MaxLines || itemIds.Length != count || quantities.Length != count || gold < 0 || gold > state.Wallet.Gold)
        {
            this.QueueStatus(session, side, gold > state.Wallet.Gold ? PlayerTradeResult.GoldLimit : PlayerTradeResult.Invalid);
            return gold > state.Wallet.Gold ? PlayerTradeResult.GoldLimit : PlayerTradeResult.Invalid;
        }

        InventoryContainer bag = state.Inventory;
        int bagCap = Math.Min(PlayerInventoryLayout.BagLimit, bag.Capacity);
        Span<PlayerTradeLine> lines = stackalloc PlayerTradeLine[MaxLines];
        for (int i = 0; i < count; i++)
        {
            ushort slot = bagSlots[i];
            if (slot >= bagCap || quantities[i] == 0 || bagSlots[..i].Contains(slot))
            {
                this.QueueStatus(session, side, PlayerTradeResult.Invalid);
                return PlayerTradeResult.Invalid;
            }

            ItemSlot live = bag.GetSlot(slot);
            if (live.IsEmpty || live.ItemId != itemIds[i] || live.Quantity < quantities[i])
            {
                this.QueueStatus(session, side, PlayerTradeResult.OfferChanged);
                return PlayerTradeResult.OfferChanged;
            }

            // TODO(ADR-059 D7): refuse bound and quest items here once the item tables carry such a flag.
            lines[i] = new PlayerTradeLine(slot, live with { Quantity = quantities[i] });
        }

        session.ReplaceOffer(side, gold, lines[..count]);
        this.QueueStatus(session, 0, PlayerTradeResult.None);
        this.QueueStatus(session, 1, PlayerTradeResult.None);
        return PlayerTradeResult.None;
    }

    /// <summary>Applies a Lock, Unlock, Confirm or Cancel press (synchronous form for the tick and tests). Call under the world lock.</summary>
    /// <param name="connectionId">Player connection.</param>
    /// <param name="sessionId">The trade.</param>
    /// <param name="action">The button.</param>
    /// <param name="revision">The offer revision the window showed.</param>
    /// <returns>The refusal or the trade's end, or <see cref="PlayerTradeResult.None"/> when the press was taken.</returns>
    public PlayerTradeResult CommandLocked(ulong connectionId, uint sessionId, PlayerTradeAction action, uint revision)
    {
        if (action == PlayerTradeAction.Cancel)
        {
            if (!this.TryGetSession(connectionId, out ActivePlayerTrade? any) || any.Id != sessionId)
            {
                return PlayerTradeResult.NotFound;
            }

            this.Close(any, PlayerTradeResult.Cancelled);
            return PlayerTradeResult.None;
        }

        if (!this.TryResolveOpen(connectionId, sessionId, out ActivePlayerTrade? session, out int side, out _))
        {
            return PlayerTradeResult.NotFound;
        }

        ulong now = _tick();
        switch (action)
        {
            case PlayerTradeAction.Lock:
                if (!session.TryLock(side, revision, now))
                {
                    this.QueueStatus(session, side, PlayerTradeResult.Invalid);
                    return PlayerTradeResult.Invalid;
                }

                break;
            case PlayerTradeAction.Unlock:
                session.Unlock();
                break;
            case PlayerTradeAction.Confirm:
                if (!session.TryConfirm(side, revision, now))
                {
                    this.QueueStatus(session, side, PlayerTradeResult.Invalid);
                    return PlayerTradeResult.Invalid;
                }

                if (session.IsConfirmedByBoth)
                {
                    PlayerTradeResult end = this.ExecuteSwap(session, now);
                    this.Close(session, end);
                    return end == PlayerTradeResult.Completed ? PlayerTradeResult.None : end;
                }

                break;
            case PlayerTradeAction.Cancel:
            default:
                return PlayerTradeResult.Invalid;
        }

        this.QueueStatus(session, 0, PlayerTradeResult.None);
        this.QueueStatus(session, 1, PlayerTradeResult.None);
        return PlayerTradeResult.None;
    }

    /// <summary>
    /// Re-checks both offers, both balances and both bags, then swaps everything at once. On any failure both bags are put
    /// back exactly as they were and no gold moves.
    /// </summary>
    private PlayerTradeResult ExecuteSwap(ActivePlayerTrade session, ulong now)
    {
        if (!_players.TryGetByConnection(session.Requester, out PlayerState? a) || !_players.TryGetByConnection(session.Target, out PlayerState? b))
        {
            return PlayerTradeResult.Disconnected;
        }

        PlayerTradeResult pair = this.CheckPair(a, b, now);
        if (pair != PlayerTradeResult.None)
        {
            return pair;
        }

        PlayerTradeOfferBook offerA = session.Offers[0];
        PlayerTradeOfferBook offerB = session.Offers[1];
        if (!StillHolds(a.Inventory, offerA) || !StillHolds(b.Inventory, offerB))
        {
            return PlayerTradeResult.OfferChanged;
        }

        if (!GoldFits(a.Wallet, offerA.Gold, offerB.Gold) || !GoldFits(b.Wallet, offerB.Gold, offerA.Gold))
        {
            return PlayerTradeResult.GoldLimit;
        }

        ItemRules rules = _itemRules();
        InventoryContainer bagA = a.Inventory;
        InventoryContainer bagB = b.Inventory;
        Span<ItemSlot> beforeA = Snapshot(bagA, ref _beforeA);
        Span<ItemSlot> beforeB = Snapshot(bagB, ref _beforeB);

        // Take every offered unit out of its bag first, so a player can receive into the slots they gave away.
        Span<ItemSlot> movingA = stackalloc ItemSlot[MaxLines];
        Span<ItemSlot> movingB = stackalloc ItemSlot[MaxLines];
        TakeOffer(bagA, offerA, movingA);
        TakeOffer(bagB, offerB, movingB);
        if (!GiveAll(bagB, movingA[..offerA.Lines.Count], rules) || !GiveAll(bagA, movingB[..offerB.Lines.Count], rules))
        {
            Restore(bagA, beforeA);
            Restore(bagB, beforeB);
            return PlayerTradeResult.NoSpace;
        }

        // Gold last: if any step fails (a balance changed after the check), every gold step already taken is reversed and
        // both bags go back exactly as they were, so the trade moves everything or nothing.
        this.BeforeGoldTransferForTest?.Invoke(a, b);
        if (!TryTransferGold(a, b, offerA.Gold, offerB.Gold, now))
        {
            Restore(bagA, beforeA);
            Restore(bagB, beforeB);
            return PlayerTradeResult.GoldLimit;
        }

        this.Publish(a, beforeA, offerA.Gold != 0 || offerB.Gold != 0);
        this.Publish(b, beforeB, offerA.Gold != 0 || offerB.Gold != 0);
        this.Audit(session, a, b);
        return PlayerTradeResult.Completed;
    }

    /// <summary>
    /// Spends both sides, then credits both (<see cref="CurrencyReason.Trade"/>, each with the other character as
    /// counterparty). On a failed step, the steps already taken are reversed with <see cref="CurrencyReason.Refund"/> (a
    /// refund of a spend always fits under the cap, and taking back a credit is always affordable) and nothing has moved.
    /// </summary>
    private static bool TryTransferGold(PlayerState a, PlayerState b, long goldA, long goldB, ulong now)
    {
        ulong idA = a.Session.PlayerNetworkId;
        ulong idB = b.Session.PlayerNetworkId;
        int done = 0;
        (Wallet Wallet, long Delta, ulong Counterparty)[] steps =
        [
            (a.Wallet, -goldA, idB),
            (b.Wallet, -goldB, idA),
            (a.Wallet, goldB, idB),
            (b.Wallet, goldA, idA),
        ];
        for (; done < steps.Length; done++)
        {
            (Wallet wallet, long delta, ulong counterparty) = steps[done];
            bool ok = delta == 0 ||
                (delta < 0
                    ? wallet.TrySpend(CurrencyKind.Gold, -delta, CurrencyReason.Trade, now, counterparty).IsOk
                    : wallet.TryCredit(CurrencyKind.Gold, delta, CurrencyReason.Trade, now, counterparty).IsOk);
            if (!ok)
            {
                break;
            }
        }

        if (done == steps.Length)
        {
            return true;
        }

        for (int i = done - 1; i >= 0; i--)
        {
            (Wallet wallet, long delta, ulong counterparty) = steps[i];
            if (delta < 0)
            {
                _ = wallet.TryCredit(CurrencyKind.Gold, -delta, CurrencyReason.Refund, now, counterparty);
            }
            else if (delta > 0)
            {
                _ = wallet.TrySpend(CurrencyKind.Gold, delta, CurrencyReason.Refund, now, counterparty);
            }
        }

        return false;
    }

    private static bool StillHolds(InventoryContainer bag, PlayerTradeOfferBook offer)
    {
        for (int i = 0; i < offer.Lines.Count; i++)
        {
            PlayerTradeLine line = offer.Lines[i];
            if (line.BagSlot >= bag.Capacity)
            {
                return false;
            }

            ItemSlot live = bag.GetSlot(line.BagSlot);
            ItemSlot offered = line.Item;
            if (live.IsEmpty ||
                live.ItemId != offered.ItemId ||
                live.InstanceId != offered.InstanceId ||
                live.UpgradeLevel != offered.UpgradeLevel ||
                live.Durability != offered.Durability ||
                live.Enchantments != offered.Enchantments ||
                live.Sockets != offered.Sockets ||
                live.Quantity < offered.Quantity)
            {
                return false;
            }
        }

        return true;
    }

    private static bool GoldFits(Wallet wallet, long gives, long receives) =>
        gives >= 0 && receives >= 0 && gives <= wallet.Gold && receives <= wallet.GoldCap - (wallet.Gold - gives);

    private static Span<ItemSlot> Snapshot(InventoryContainer bag, ref ItemSlot[] scratch)
    {
        if (scratch.Length < bag.Capacity)
        {
            scratch = new ItemSlot[bag.Capacity];
        }

        Span<ItemSlot> copy = scratch.AsSpan(0, bag.Capacity);
        bag.Slots.CopyTo(copy);
        return copy;
    }

    private static void Restore(InventoryContainer bag, ReadOnlySpan<ItemSlot> before)
    {
        for (int i = 0; i < before.Length; i++)
        {
            bag.SetSlot(i, before[i]);
        }
    }

    private static void TakeOffer(InventoryContainer bag, PlayerTradeOfferBook offer, Span<ItemSlot> moving)
    {
        for (int i = 0; i < offer.Lines.Count; i++)
        {
            PlayerTradeLine line = offer.Lines[i];
            ItemSlot live = bag.GetSlot(line.BagSlot);
            int units = line.Item.Quantity;
            int left = live.Quantity - units;
            bag.SetSlot(line.BagSlot, left > 0 ? live with { Quantity = left } : ItemSlot.Empty);

            // The live item (current freshness included) changes hands, with the offered count.
            moving[i] = live with { Quantity = units };
        }
    }

    private static bool GiveAll(InventoryContainer bag, ReadOnlySpan<ItemSlot> incoming, ItemRules rules)
    {
        for (int i = 0; i < incoming.Length; i++)
        {
            ItemSlot item = incoming[i];
            if (PlayerInventoryLayout.TryAddBagItem(bag, in item, rules.GetMaxStackSize(item.ItemId)) > 0)
            {
                return false;
            }
        }

        return true;
    }

    private void Publish(PlayerState state, ReadOnlySpan<ItemSlot> before, bool walletChanged)
    {
        ulong connectionId = state.Session.ConnectionId;
        _modified.Clear();
        InventorySlotRules.CollectModifiedSlots(before, state.Inventory.Slots, _modified);
        for (int i = 0; i < _modified.Count; i++)
        {
            _outbound.Pending.SlotChanges.Add(new OutboundSlotChange(connectionId, _modified[i].SlotIndex, _modified[i].Slot));
        }

        if (walletChanged)
        {
            _outbound.Pending.WalletSyncs.Add(new OutboundWalletSync(connectionId, state.Wallet.Gold, state.Wallet.Diamonds, state.Wallet.Sequence));
        }

        _onTraded(state);
    }

    private void Audit(ActivePlayerTrade session, PlayerState a, PlayerState b)
    {
        if (!_logger.IsEnabled(LogLevel.Information))
        {
            return;
        }

        _logger.LogInformation(
            "Trade {TradeId} completed: {NameA} ({CharacterA}) gave {GoldA} gold and [{ItemsA}]; {NameB} ({CharacterB}) gave {GoldB} gold and [{ItemsB}].",
            session.Id,
            a.Session.CharacterName,
            a.Session.CharacterId,
            session.Offers[0].Gold,
            Describe(session.Offers[0]),
            b.Session.CharacterName,
            b.Session.CharacterId,
            session.Offers[1].Gold,
            Describe(session.Offers[1]));
    }

    private static string Describe(PlayerTradeOfferBook offer)
    {
        if (offer.Lines.Count == 0)
        {
            return string.Empty;
        }

        System.Text.StringBuilder text = new();
        for (int i = 0; i < offer.Lines.Count; i++)
        {
            ItemSlot item = offer.Lines[i].Item;
            _ = text.Append(i == 0 ? string.Empty : ", ")
                .Append(System.Globalization.CultureInfo.InvariantCulture, $"{item.ItemId}x{item.Quantity}");
            if (item.UpgradeLevel > 0)
            {
                _ = text.Append(System.Globalization.CultureInfo.InvariantCulture, $"+{item.UpgradeLevel}");
            }

            if (!item.Enchantments.IsEmpty)
            {
                _ = text.Append(System.Globalization.CultureInfo.InvariantCulture, $" e{item.Enchantments.PackedLines:X}");
            }

            if (!item.Sockets.IsEmpty)
            {
                _ = text.Append(System.Globalization.CultureInfo.InvariantCulture, $" g{item.Sockets.Packed:X}");
            }
        }

        return text.ToString();
    }

    private PlayerTradeResult CheckRunning(ActivePlayerTrade session, ulong now)
    {
        if (session.Phase == PlayerTradePhase.Requested)
        {
            return now - session.StartTick >= (ulong)RequestTimeoutSeconds * _tickRate ? PlayerTradeResult.TimedOut : PlayerTradeResult.None;
        }

        if (!_players.TryGetByConnection(session.Requester, out PlayerState? a) || !_players.TryGetByConnection(session.Target, out PlayerState? b))
        {
            return PlayerTradeResult.Disconnected;
        }

        return this.CheckPair(a, b, now);
    }

    /// <summary>Both players alive, out of combat and within <see cref="ReachTiles"/> of each other.</summary>
    private PlayerTradeResult CheckPair(PlayerState a, PlayerState b, ulong now)
    {
        // A held character (ADR-085) is not saved with its partner, which ADR-059 D4 needs.
        if (a.IsDead || b.IsDead || a.Bout is not null || b.Bout is not null || a.IsLingering || b.IsLingering || _isHeld(a) || _isHeld(b) || !_simulation.Entities.HasTransform(a.Entity) || !_simulation.Entities.HasTransform(b.Entity))
        {
            return PlayerTradeResult.Busy;
        }

        if (a.IsInCombat(now, _tickRate, CombatWindowSeconds) || b.IsInCombat(now, _tickRate, CombatWindowSeconds))
        {
            return PlayerTradeResult.InCombat;
        }

        Vector2 pa = _simulation.Entities.GetTransform(a.Entity).Position;
        Vector2 pb = _simulation.Entities.GetTransform(b.Entity).Position;
        float reach = ReachTiles * _tileSize;
        return Vector2.DistanceSquared(pa, pb) > reach * reach ? PlayerTradeResult.TooFar : PlayerTradeResult.None;
    }

    // Checks the limit without charging it: only a request that is actually sent counts (RecordRequest).
    private PlayerTradeResult CheckRateLimit(PlayerState requester, ulong now)
    {
        _ = _requestWindows.TryGetValue(requester.Session.CharacterId, out RequestWindow window);
        return window.IsFull(now, (ulong)RequestWindowSeconds * _tickRate) ? PlayerTradeResult.RateLimited : PlayerTradeResult.None;
    }

    private void RecordRequest(PlayerState requester, ulong now)
    {
        Guid key = requester.Session.CharacterId;
        _ = _requestWindows.TryGetValue(key, out RequestWindow window);
        window.Record(now, (ulong)RequestWindowSeconds * _tickRate);
        _requestWindows[key] = window;
    }

    private void PruneCooldowns(ulong now)
    {
        _expiredCooldowns.Clear();
        foreach (KeyValuePair<(Guid From, Guid To), ulong> kvp in _declineUntil)
        {
            if (now >= kvp.Value)
            {
                _expiredCooldowns.Add(kvp.Key);
            }
        }

        for (int i = 0; i < _expiredCooldowns.Count; i++)
        {
            _ = _declineUntil.Remove(_expiredCooldowns[i]);
        }

        _expiredCooldowns.Clear();
        ulong span = (ulong)RequestWindowSeconds * _tickRate;
        foreach (KeyValuePair<Guid, RequestWindow> kvp in _requestWindows)
        {
            if (kvp.Value.IsStale(now, span))
            {
                _expiredCooldowns.Add((kvp.Key, Guid.Empty));
            }
        }

        for (int i = 0; i < _expiredCooldowns.Count; i++)
        {
            _ = _requestWindows.Remove(_expiredCooldowns[i].From);
        }

        _expiredCooldowns.Clear();
    }

    private bool TryResolveOpen(
        ulong connectionId,
        uint sessionId,
        [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out ActivePlayerTrade? session,
        out int side,
        [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out PlayerState? state)
    {
        side = -1;
        state = null;
        if (!_byConnection.TryGetValue(connectionId, out session) ||
            session.Id != sessionId ||
            !session.IsRunning ||
            !_players.TryGetByConnection(connectionId, out state))
        {
            session = null;
            return false;
        }

        side = session.SideOf(connectionId);
        return side >= 0;
    }

    private void Close(ActivePlayerTrade session, PlayerTradeResult result)
    {
        if (!session.TryClose())
        {
            return;
        }

        _ = _sessions.Remove(session);
        RemoveIfSame(_byConnection, session.Requester, session);
        RemoveIfSame(_byConnection, session.Target, session);
        RemoveIfSame(_pendingByTarget, session.Target, session);

        // The invited player of an unanswered request also hears that it ended, so its notice goes away.
        this.QueueStatus(session, 0, result);
        this.QueueStatus(session, 1, result);
    }

    private static void RemoveIfSame(Dictionary<ulong, ActivePlayerTrade> map, ulong connectionId, ActivePlayerTrade session)
    {
        if (map.TryGetValue(connectionId, out ActivePlayerTrade? held) && ReferenceEquals(held, session))
        {
            _ = map.Remove(connectionId);
        }
    }

    private void QueueRefusal(ulong connectionId, PlayerTradeResult result, PlayerState? partner)
    {
        _outbound.Pending.PlayerTradeStatuses.Add(new OutboundPlayerTradeStatus(
            connectionId,
            new PlayerTradeStatusSnapshot(
                0,
                PlayerTradePhase.Closed,
                result,
                partner?.Session.PlayerNetworkId ?? 0UL,
                partner?.Session.CharacterName ?? string.Empty,
                0,
                0,
                0,
                0,
                0,
                0,
                null)));
    }

    /// <summary>Queues the trade as <paramref name="side"/> sees it, when that player is still in the world.</summary>
    private void QueueStatus(ActivePlayerTrade session, int side, PlayerTradeResult result)
    {
        ulong connectionId = session.ConnectionOf(side);
        int other = 1 - side;
        if (!_players.TryGetByConnection(connectionId, out _))
        {
            return;
        }

        // An unanswered request is shown to the requester as a status; the invited player only hears its end.
        if (side == 1 && session.Phase == PlayerTradePhase.Requested)
        {
            return;
        }

        _ = _players.TryGetByConnection(session.ConnectionOf(other), out PlayerState? partner);
        PlayerTradeOfferBook mine = session.Offers[side];
        PlayerTradeOfferBook theirs = session.Offers[other];
        int total = mine.Lines.Count + theirs.Lines.Count;
        PlayerTradeLine[]? lines = total == 0 ? null : new PlayerTradeLine[total];
        for (int i = 0; i < mine.Lines.Count; i++)
        {
            lines![i] = mine.Lines[i];
        }

        for (int i = 0; i < theirs.Lines.Count; i++)
        {
            lines![mine.Lines.Count + i] = theirs.Lines[i];
        }

        byte flags = (byte)(
            (session.IsLocked(side) ? PlayerTradeStatus.FlagMyLocked : 0) |
            (session.IsLocked(other) ? PlayerTradeStatus.FlagTheirLocked : 0) |
            (session.IsConfirmed(side) ? PlayerTradeStatus.FlagMyConfirmed : 0) |
            (session.IsConfirmed(other) ? PlayerTradeStatus.FlagTheirConfirmed : 0));
        ushort countdownMs = 0;
        if (session.Phase == PlayerTradePhase.Locked)
        {
            ulong now = _tick();
            ulong opens = session.ConfirmOpensAt;
            countdownMs = opens > now ? (ushort)Math.Min(ushort.MaxValue, (opens - now) * 1000UL / _tickRate) : (ushort)0;
        }

        _outbound.Pending.PlayerTradeStatuses.Add(new OutboundPlayerTradeStatus(
            connectionId,
            new PlayerTradeStatusSnapshot(
                session.Id,
                session.Phase,
                result,
                partner?.Session.PlayerNetworkId ?? 0UL,
                partner?.Session.CharacterName ?? string.Empty,
                session.Revision,
                countdownMs,
                flags,
                mine.Gold,
                theirs.Gold,
                mine.Lines.Count,
                lines)));
    }

    private WorldMutationOutcome Execute(WorldCommand command)
    {
        ulong target = (uint)command.TileX | ((ulong)(uint)command.TileY << 32);
        // Only the four trade kinds are ever queued here.
        PlayerTradeResult result =
            command.Kind == WorldCommandKind.PlayerTradeRequest ? this.RequestLocked(command.ConnectionId, target)
            : command.Kind == WorldCommandKind.PlayerTradeRespond ? this.RespondLocked(command.ConnectionId, target, command.Arg0 != 0)
            : command.Kind == WorldCommandKind.PlayerTradeOffer && command.Payload is OfferPayload offer
                ? this.OfferLocked(command.ConnectionId, (uint)target, offer.Gold, offer.BagSlots, offer.ItemIds, offer.Quantities)
            : command.Kind == WorldCommandKind.PlayerTradeCommand
                ? this.CommandLocked(command.ConnectionId, (uint)target, (PlayerTradeAction)(byte)command.Arg0, unchecked((uint)command.Arg2))
            : PlayerTradeResult.Invalid;

        // The players already hear the outcome as a PlayerTradeStatus; the command itself was taken.
        return new WorldMutationOutcome(OpStatus.Ok, (uint)result);
    }

    /// <summary>An offer's variable-length lines, carried through the command queue (normal path, not the tick).</summary>
    private sealed record OfferPayload(long Gold, ushort[] BagSlots, ushort[] ItemIds, ushort[] Quantities);

    /// <summary>The ticks of a player's last <see cref="MaxRequestsPerWindow"/> requests.</summary>
    private struct RequestWindow
    {
        private ulong _t0;
        private ulong _t1;
        private ulong _t2;
        private int _count;

        /// <summary>Gets whether every recorded request left the window (the entry can go).</summary>
        public readonly bool IsStale(ulong now, ulong span) =>
            _count == 0 || now - (_count == 1 ? _t0 : _count == 2 ? _t1 : _t2) >= span;

        /// <summary>Gets whether the window already holds <see cref="MaxRequestsPerWindow"/> requests younger than <paramref name="span"/>.</summary>
        public readonly bool IsFull(ulong now, ulong span)
        {
            int live = 0;
            live += _count > 0 && now - _t0 < span ? 1 : 0;
            live += _count > 1 && now - _t1 < span ? 1 : 0;
            live += _count > 2 && now - _t2 < span ? 1 : 0;
            return live >= MaxRequestsPerWindow;
        }

        /// <summary>Records a sent request at <paramref name="now"/> (call only when <see cref="IsFull"/> is false).</summary>
        public void Record(ulong now, ulong span)
        {
            // Drop requests older than the window (oldest first).
            while (_count > 0 && now - _t0 >= span)
            {
                _t0 = _t1;
                _t1 = _t2;
                _count--;
            }

            switch (_count)
            {
                case 0: _t0 = now; break;
                case 1: _t1 = now; break;
                default: _t2 = now; break;
            }

            _count = Math.Min(_count + 1, MaxRequestsPerWindow);
        }
    }

    /// <summary>A trade request to mirror in the invited player's chat (ADR-059 D10).</summary>
    /// <param name="TargetConnectionId">The invited player's connection.</param>
    /// <param name="RequesterNetworkId">The requesting player's network id.</param>
    /// <param name="RequesterName">The requesting player's name (the line's argument).</param>
    internal readonly record struct ChatOffer(ulong TargetConnectionId, ulong RequesterNetworkId, string RequesterName);
}
