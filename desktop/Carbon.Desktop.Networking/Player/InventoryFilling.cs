// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Contracts.Items.Inventory.C2S;
using Carbon.Contracts.Items.Inventory.S2C;
using Carbon.Desktop.Networking.Session;
using Carbon.Items.Containers;
using Nalix.Codec.Pooling;
using Nalix.SDK.Options;
using Nalix.SDK.Transport;

namespace Carbon.Desktop.Networking.Player;

/// <summary>
/// Fills the bag from the server: the request for the whole of it, the second container the list is read into, and
/// asking again until it is complete. It tells the news when the bag's arrival changes.
/// </summary>
/// <param name="bag">The bag on screen.</param>
/// <param name="news">What is told of gains; what is in the bag at either edge of a sync is not news.</param>
/// <param name="outbox">Where the request goes.</param>
internal sealed class InventoryFilling(InventoryBag bag, InventoryGainTracker news, PacketOutbox outbox)
{
    private const int SnapshotTimeoutMs = 5000;
    private const int SnapshotRetryMs = 2000;

    private readonly InventoryBag _bag = bag ?? throw new ArgumentNullException(nameof(bag));
    private readonly InventoryGainTracker _news = news ?? throw new ArgumentNullException(nameof(news));
    private readonly PacketOutbox _outbox = outbox ?? throw new ArgumentNullException(nameof(outbox));
    private IncomingBag? _incoming;

    /// <summary>Empties the bag, and drops the list being read.</summary>
    public void ForgetLocked()
    {
        _bag.ForgetLocked();
        _news.RebaseLocked();
        _incoming = null;
    }

    /// <summary>Takes a slot the server pushed while the list is read, so the list does not undo it.</summary>
    public void PushLocked(int slotIndex, in ItemSlot slot) => _incoming?.Push(slotIndex, in slot);

    /// <summary>
    /// Reads the server's whole bag into a new container and, only once the list is complete, puts it on screen. Until
    /// then the bag on screen stays as it was, and pushed changes go into both.
    /// </summary>
    /// <exception cref="TimeoutException">The server stayed silent too long.</exception>
    /// <exception cref="OperationCanceledException"><paramref name="ct"/> ran out before the list was complete.</exception>
    public async Task FetchAsync(TcpSession tcp, RequestOptions reqOpts, CancellationToken ct)
    {
        IncomingBag incoming = new(_bag.Container.Capacity);
        lock (_bag.Gate)
        {
            _bag.ExpectLocked();
            _news.RebaseLocked();
            _incoming = incoming;
        }

        using PacketScope<InventoryRequest> lease = PacketFactory<InventoryRequest>.Acquire();
        await foreach (InventorySlotItem item in tcp.StreamAnsweredAsync<InventorySlotItem>(
            lease.Value,
            reqOpts,
            ct).ConfigureAwait(false))
        {
            if (item.IsTerminator || item.SlotIndex >= _bag.Container.Capacity)
            {
                continue;
            }

            ItemSlot slot = new WireItem(
                item.Durability, item.UpgradeLevel, item.EnchantLines, item.EnchantCount, item.Sockets, item.FreshnessSeconds)
                .Read(item.ItemId, item.Count);
            lock (_bag.Gate)
            {
                incoming.Take(item.SlotIndex, in slot);
            }
        }

        lock (_bag.Gate)
        {
            // Emptied or asked for again meanwhile: this list is no longer the bag.
            if (!ReferenceEquals(_incoming, incoming))
            {
                return;
            }

            _incoming = null;
            _bag.ReplaceLocked(incoming.Items);
            _news.RebaseLocked();
        }
    }

    /// <summary>
    /// Asks for the bag until it is complete, one limited request at a time, for as long as <paramref name="tcp"/> is the
    /// session's connection.
    /// </summary>
    public async Task RefillAsync(TcpSession tcp, RequestOptions reqOpts, CancellationToken ct)
    {
        while (!ct.IsCancellationRequested && tcp.IsConnected && ReferenceEquals(_outbox.Current, tcp))
        {
            try
            {
                using CancellationTokenSource limit = CancellationTokenSource.CreateLinkedTokenSource(ct);
                limit.CancelAfter(SnapshotTimeoutMs);
                await this.FetchAsync(tcp, reqOpts, limit.Token).ConfigureAwait(false);
                return;
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                // Refused, unanswered or cut off: the old bag stays on screen and the next request replaces it.
            }

            try
            {
                await Task.Delay(SnapshotRetryMs, ct).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }
    }

    // The bag being read. A slot pushed during the read is newer than, or about to be pushed again after, the list's line.
    private sealed class IncomingBag(int capacity)
    {
        private readonly bool[] _pushed = new bool[capacity];

        public InventoryContainer Items { get; } = new(capacity);

        public void Take(int slotIndex, in ItemSlot slot)
        {
            if (!_pushed[slotIndex])
            {
                this.Items.SetSlot(slotIndex, in slot);
            }
        }

        public void Push(int slotIndex, in ItemSlot slot)
        {
            if ((uint)slotIndex < (uint)_pushed.Length)
            {
                _pushed[slotIndex] = true;
                this.Items.SetSlot(slotIndex, in slot);
            }
        }
    }
}
