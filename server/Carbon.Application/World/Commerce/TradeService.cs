// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Hosting;
using Carbon.Items.Catalog;
using System;
using System.Threading.Tasks;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Commerce;
using Carbon.Application.World.Commands;
using Carbon.Contracts.Common;
using Carbon.Contracts.Items.Traders;
using Carbon.Economy.Trading;

namespace Carbon.Application.World.Commerce;

/// <summary>
/// The port of trading with village traders (ADR-025): requests are queued like every world command (ADR-017) and drained
/// on the tick under the world lock, where the <see cref="TraderCounter"/> serves them.
/// </summary>
internal sealed class TradeService : IClosesWithWorld, IWorldTradeService
{
    private readonly WorldCommandQueue _commands = new();
    private readonly TraderCounter _counter;
    private readonly Func<ulong, bool> _isBagFrozen;

    // Cached once: a method-group conversion per tick would allocate a delegate on the hot path.
    private readonly Func<WorldCommand, WorldMutationOutcome> _execute;

    /// <summary>Initializes a new instance of the <see cref="TradeService"/> class.</summary>
    public TradeService(TraderCounter counter, Func<ulong, bool> isBagFrozen)
    {
        _counter = counter ?? throw new ArgumentNullException(nameof(counter));
        _isBagFrozen = isBagFrozen ?? throw new ArgumentNullException(nameof(isBagFrozen));
        _execute = this.Execute;
    }

    /// <summary>Completes every queued, unprocessed trade command with a failure status (host shutdown, ADR-017 D4).</summary>
    public void FailPending() => _commands.FailAll(OpStatus.Conflict);

    /// <inheritdoc/>
    public void CloseLocked()
    {
    }

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitTraderOpenAsync(ulong connectionId, ulong traderNetworkId) =>
        _commands.SubmitTargetedAsync(WorldCommandKind.TraderOpen, connectionId, traderNetworkId, 0, 0, 0);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitTraderSellBatchAsync(ulong connectionId, ulong traderNetworkId, ushort[] slotIndices, ushort[] itemIds, ushort[] quantities, long expectedGold)
    {
        ArgumentNullException.ThrowIfNull(slotIndices);
        ArgumentNullException.ThrowIfNull(itemIds);
        ArgumentNullException.ThrowIfNull(quantities);
        return !IsWellFormed(slotIndices.Length, itemIds.Length, quantities.Length, PlayerInventoryLayout.BagLimit)
            ? ValueTask.FromResult(TradeRefusal.Of(OpStatus.Invalid, TradeBatchError.InvalidRequest))
            : _commands.SubmitTargetedAsync(WorldCommandKind.TraderSellBatch, connectionId, traderNetworkId, new BatchPayload(slotIndices, null, itemIds, quantities, 0, expectedGold));
    }

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitTraderBuyBatchAsync(ulong connectionId, ulong traderNetworkId, long epoch, byte[] stockSlots, ushort[] itemIds, ushort[] quantities, long expectedGold)
    {
        ArgumentNullException.ThrowIfNull(stockSlots);
        ArgumentNullException.ThrowIfNull(itemIds);
        ArgumentNullException.ThrowIfNull(quantities);
        return !IsWellFormed(stockSlots.Length, itemIds.Length, quantities.Length, TraderCatalog.MaxSlots)
            ? ValueTask.FromResult(TradeRefusal.Of(OpStatus.Invalid, TradeBatchError.InvalidRequest))
            : _commands.SubmitTargetedAsync(WorldCommandKind.TraderBuyBatch, connectionId, traderNetworkId, new BatchPayload(null, stockSlots, itemIds, quantities, epoch, expectedGold));
    }

    /// <summary>Runs the queued trade requests. Call on the tick, under the world lock.</summary>
    public void DrainLocked() => _commands.Drain(_execute);

    private static bool IsWellFormed(int slots, int items, int quantities, int maxLines) =>
        slots > 0 && slots <= maxLines && items == slots && quantities == slots;

    private WorldMutationOutcome Execute(WorldCommand command)
    {
        ulong trader = (uint)command.TileX | ((ulong)(uint)command.TileY << 32);
        if (command.Kind is WorldCommandKind.TraderSellBatch or WorldCommandKind.TraderBuyBatch)
        {
            // A bag frozen by an open player-to-player trade sells and buys nothing (ADR-059).
            return _isBagFrozen(command.ConnectionId)
                ? TradeRefusal.Of(OpStatus.Forbidden, TradeBatchError.InvalidRequest)
                : this.ExecuteBatch(command, trader);
        }

        // This queue takes trade commands alone, so anything else is refused.
        OpStatus status = command.Kind == WorldCommandKind.TraderOpen ? _counter.Open(command.ConnectionId, trader) : OpStatus.Invalid;
        return new WorldMutationOutcome(status, 0);
    }

    private WorldMutationOutcome ExecuteBatch(in WorldCommand command, ulong trader)
    {
        if (command.Payload is not BatchPayload batch)
        {
            return TradeRefusal.Of(OpStatus.Invalid, TradeBatchError.InvalidRequest);
        }

        int lineCount = batch.SellSlots?.Length ?? batch.BuySlots?.Length ?? 0;
        if (lineCount == 0 || lineCount > PlayerInventoryLayout.BagLimit)
        {
            return TradeRefusal.Of(OpStatus.Invalid, TradeBatchError.InvalidRequest);
        }

        Span<TradeLine> lines = stackalloc TradeLine[PlayerInventoryLayout.BagLimit];
        if (batch.SellSlots is { } sellSlots)
        {
            for (int i = 0; i < lineCount; i++)
            {
                lines[i] = new TradeLine(sellSlots[i], batch.ItemIds[i], batch.Quantities[i]);
            }
        }
        else
        {
            byte[] buySlots = batch.BuySlots!;
            for (int i = 0; i < lineCount; i++)
            {
                lines[i] = new TradeLine(buySlots[i], batch.ItemIds[i], batch.Quantities[i]);
            }
        }

        ReadOnlySpan<TradeLine> used = lines[..lineCount];
        return command.Kind == WorldCommandKind.TraderSellBatch
            ? _counter.SellBatch(command.ConnectionId, trader, used, batch.ExpectedGold)
            : _counter.BuyBatch(command.ConnectionId, trader, used, batch.Epoch, batch.ExpectedGold);
    }

    /// <summary>The lines of a queued basket or cart (allocated on the I/O thread, read on the tick).</summary>
    private sealed record BatchPayload(ushort[]? SellSlots, byte[]? BuySlots, ushort[] ItemIds, ushort[] Quantities, long Epoch, long ExpectedGold);
}
