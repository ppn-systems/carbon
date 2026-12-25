// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Items;
using Carbon.Contracts.Items.C2S;
using Carbon.Contracts.Items.S2C;
using Carbon.Desktop.Abstractions.World.Smelting;
using Carbon.Desktop.Networking.Session;
using Nalix.SDK.Transport;
using Nalix.SDK.Transport.Extensions;

namespace Carbon.Desktop.Networking.Smelting;

/// <summary>
/// Furnace smelting (ADR-053): sends <see cref="FurnaceOpenRequest"/> and <see cref="FurnaceTransferRequest"/>, and keeps
/// the latest <see cref="FurnaceStatus"/> of the furnace the player opened for the window. The window checks a transfer
/// against the synced smelting table before sending it and toasts why it cannot go; the server checks it again.
/// </summary>
/// <param name="reached">Starts the player's own reach for a tile.</param>
/// <param name="outbox">Where it sends from.</param>
internal sealed class FurnaceSession(PacketOutbox outbox, Action<PlayerAct, int, int> reached) : SessionFeature, IFurnaceSession
{
    private readonly PacketOutbox _outbox = outbox ?? throw new ArgumentNullException(nameof(outbox));
    private readonly Action<PlayerAct, int, int> _reached = reached ?? throw new ArgumentNullException(nameof(reached));
    private FurnaceView? _active;
    private long _requested = long.MinValue;

    /// <inheritdoc/>
    public FurnaceView? Active => Volatile.Read(ref _active);

    /// <inheritdoc/>
    public bool TryOpen(int tileX, int tileY)
    {
        if (this.Connected() is not TcpSession session)
        {
            return false;
        }

        this.ExpectTileResponse(tileX, tileY);
        _reached(PlayerAct.Reach, tileX, tileY);
        _ = PacketOutbox.SendAsync<FurnaceOpenRequest>(session, p =>
        {
            p.TileX = tileX;
            p.TileY = tileY;
            p.Open = true;
        });
        return true;
    }

    /// <inheritdoc/>
    public bool TryPut(FurnaceSlot slot, ushort bagSlot, ushort quantity, ushort expectedItemId) =>
        this.Transfer(slot, take: false, bagSlot, quantity, expectedItemId);

    /// <inheritdoc/>
    public bool TryTake(FurnaceSlot slot, ushort expectedItemId) =>
        this.Transfer(slot, take: true, 0, 0, expectedItemId);

    /// <inheritdoc/>
    public void Close()
    {
        FurnaceView? open = Interlocked.Exchange(ref _active, null);
        Volatile.Write(ref _requested, long.MinValue);
        if (open is not null && this.Connected() is TcpSession session)
        {
            _ = PacketOutbox.SendAsync<FurnaceOpenRequest>(session, p =>
            {
                p.TileX = open.TileX;
                p.TileY = open.TileY;
                p.Open = false;
            });
        }
    }

    internal void ExpectTileResponse(int tileX, int tileY) => Volatile.Write(ref _requested, Pack(tileX, tileY));

    /// <summary>Takes a pushed furnace state (network thread).</summary>
    /// <param name="pkt">The packet.</param>
    public void OnStatus(FurnaceStatus pkt)
    {
        ArgumentNullException.ThrowIfNull(pkt);

        // Only the furnace the player asked for opens (a late push after closing the window is ignored).
        if (Pack(pkt.TileX, pkt.TileY) != Volatile.Read(ref _requested))
        {
            return;
        }

        // The furnace is gone or no longer the player's to use: the window closes.
        if (pkt.Status is OpStatus.NotFound or OpStatus.Forbidden)
        {
            Volatile.Write(ref _requested, long.MinValue);
            Volatile.Write(ref _active, null);
            return;
        }

        FurnaceView view = new(
            pkt.TileX,
            pkt.TileY,
            pkt.InputItemId,
            pkt.InputCount,
            pkt.FuelItemId,
            pkt.FuelCount,
            pkt.OutputItemId,
            pkt.OutputCount,
            pkt.FuelCharge,
            pkt.FuelChargeMax,
            pkt.ProgressSeconds,
            pkt.SmeltSeconds,
            pkt.IsLit,
            DateTimeOffset.UtcNow);
        Volatile.Write(ref _active, view);
    }

    private bool Transfer(FurnaceSlot slot, bool take, ushort bagSlot, ushort quantity, ushort expectedItemId)
    {
        if (this.Active is not FurnaceView open || this.Connected() is not TcpSession session)
        {
            return false;
        }

        _ = PacketOutbox.SendAsync<FurnaceTransferRequest>(session, p =>
        {
            p.TileX = open.TileX;
            p.TileY = open.TileY;
            p.Slot = slot;
            p.Take = take;
            p.BagSlot = bagSlot;
            p.Quantity = quantity;
            p.ExpectedItemId = expectedItemId;
        });
        return true;
    }

    private TcpSession? Connected() => _outbox.Ready is { IsConnected: true } session ? session : null;

    private static long Pack(int tileX, int tileY) => ((long)tileX << 32) | (uint)tileY;

    /// <inheritdoc/>
    public override void Subscribe(TcpSession tcp, CompositeSubscription subscriptions) => subscriptions.Add(tcp.On<FurnaceStatus>(this.OnStatus));

    /// <inheritdoc/>
    public override void OnConnectionLost() => this.Close();

    /// <inheritdoc/>
    public override void OnWorldLeft() => this.Close();
}
