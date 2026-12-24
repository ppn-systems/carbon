// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Diagnostics.CodeAnalysis;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Contracts.Common;
using Carbon.Contracts.Items.C2S;
using Carbon.Contracts.Items.S2C;
using Carbon.Desktop.Abstractions.World.Storage;
using Carbon.Items.Containers;
using Carbon.Items.Enchanting;
using Carbon.Items.Sockets;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Codec.DataFrames;
using Nalix.Codec.Pooling;
using Nalix.SDK.Transport;

namespace Carbon.Desktop.Networking.Storage;

/// <summary>
/// Storage chests (ADR-072): sends <see cref="ChestOpenRequest"/> and <see cref="ChestTransferRequest"/>, and keeps
/// the latest <see cref="ChestStatus"/> of the chest the player opened.
/// </summary>
/// <param name="tcp">Gets the TCP session while the world session is ready, else <see langword="null"/>.</param>
public sealed class ChestSession(Func<TcpSession?> tcp) : IChestSession
{
    private const int DefaultCapacity = 27;

    private readonly Func<TcpSession?> _tcp = tcp ?? throw new ArgumentNullException(nameof(tcp));
    private ChestView? _active;
    private long _requested = long.MinValue;
    private int _openFailureStatus = (int)OpStatus.Ok;

    /// <inheritdoc/>
    public ChestView? Active => Volatile.Read(ref _active);

    /// <inheritdoc/>
    public bool TryOpen(int tileX, int tileY)
    {
        if (this.Connected() is not TcpSession session)
        {
            return false;
        }

        Volatile.Write(ref _requested, Pack(tileX, tileY));
        Volatile.Write(ref _openFailureStatus, (int)OpStatus.Ok);
        _ = SendAsync<ChestOpenRequest>(session, p =>
        {
            p.TileX = tileX;
            p.TileY = tileY;
            p.Open = true;
        });
        return true;
    }

    /// <inheritdoc/>
    public bool TryPut(byte chestSlot, ushort bagSlot, ushort quantity, ushort expectedItemId) =>
        this.Transfer(chestSlot, take: false, bagSlot, quantity, expectedItemId);

    /// <inheritdoc/>
    public bool TryTake(byte chestSlot, ushort bagSlot, ushort quantity, ushort expectedItemId) =>
        this.Transfer(chestSlot, take: true, bagSlot, quantity, expectedItemId);

    /// <summary>Forgets the chest and a refusal not shown yet (the world session ended).</summary>
    public void Reset()
    {
        this.Close();
        Volatile.Write(ref _openFailureStatus, (int)OpStatus.Ok);
    }

    /// <inheritdoc/>
    public void Close()
    {
        ChestView? open = Interlocked.Exchange(ref _active, null);
        Volatile.Write(ref _requested, long.MinValue);
        if (open is not null && this.Connected() is TcpSession session)
        {
            _ = SendAsync<ChestOpenRequest>(session, p =>
            {
                p.TileX = open.TileX;
                p.TileY = open.TileY;
                p.Open = false;
            });
        }
    }

    /// <inheritdoc/>
    public OpStatus TryTakeOpenFailure() =>
        (OpStatus)Interlocked.Exchange(ref _openFailureStatus, (int)OpStatus.Ok);

    internal void ExpectTileResponse(int tileX, int tileY) => Volatile.Write(ref _requested, Pack(tileX, tileY));

    /// <summary>Takes a pushed chest state (network thread).</summary>
    public void OnStatus(ChestStatus pkt)
    {
        ArgumentNullException.ThrowIfNull(pkt);

        if (Pack(pkt.TileX, pkt.TileY) != Volatile.Read(ref _requested))
        {
            return;
        }

        if (pkt.Status != OpStatus.Ok)
        {
            if (pkt.Status == OpStatus.Forbidden)
            {
                Volatile.Write(ref _requested, long.MinValue);
                Volatile.Write(ref _active, null);
                Volatile.Write(ref _openFailureStatus, (int)pkt.Status);
            }
            else if (pkt.Status == OpStatus.NotFound)
            {
                Volatile.Write(ref _requested, long.MinValue);
                Volatile.Write(ref _active, null);
            }

            return;
        }

        int capacity = Math.Max((int)pkt.Capacity, DefaultCapacity);
        ItemSlot[] slots = new ItemSlot[capacity];
        byte[] indices = pkt.SlotIndices;
        ushort[] itemIds = pkt.ItemIds;
        int[] quantities = pkt.Quantities;
        float[] durabilities = pkt.Durabilities;
        byte[] upgradeLevels = pkt.UpgradeLevels;
        float[] freshnessSeconds = pkt.FreshnessSeconds;
        ulong[] enchantLines = pkt.EnchantLines;
        byte[] enchantCounts = pkt.EnchantCounts;

        int count = indices.Length;
        for (int i = 0; i < count; i++)
        {
            int slotIndex = indices[i];
            if ((uint)slotIndex >= (uint)capacity ||
                i >= itemIds.Length ||
                i >= quantities.Length)
            {
                continue;
            }

            ushort itemId = itemIds[i];
            int qty = quantities[i];
            if (itemId == 0 || qty <= 0)
            {
                continue;
            }

            float durability = i < durabilities.Length ? durabilities[i] : 0f;
            byte upgrade = i < upgradeLevels.Length ? upgradeLevels[i] : (byte)0;
            float freshness = i < freshnessSeconds.Length ? freshnessSeconds[i] : 0f;
            ulong lines = i < enchantLines.Length ? enchantLines[i] : 0UL;
            byte enchantCount = i < enchantCounts.Length ? enchantCounts[i] : (byte)0;

            slots[slotIndex] = new ItemSlot(
                itemId,
                qty,
                InstanceId: 0UL,
                Durability: durability,
                UpgradeLevel: upgrade,
                FreshnessSeconds: freshness,
                Enchantments: new ItemEnchantments(lines, enchantCount),
                Sockets: new ItemSockets(i < pkt.Sockets.Length ? pkt.Sockets[i] : (ushort)0));
        }

        Volatile.Write(ref _active, new ChestView(pkt.TileX, pkt.TileY, capacity, slots));
    }

    private bool Transfer(byte chestSlot, bool take, ushort bagSlot, ushort quantity, ushort expectedItemId)
    {
        if (this.Active is not ChestView open || this.Connected() is not TcpSession session)
        {
            return false;
        }

        _ = SendAsync<ChestTransferRequest>(session, p =>
        {
            p.TileX = open.TileX;
            p.TileY = open.TileY;
            p.ChestSlot = chestSlot;
            p.Take = take;
            p.BagSlot = bagSlot;
            p.Quantity = quantity;
            p.ExpectedItemId = expectedItemId;
        });
        return true;
    }

    private TcpSession? Connected() => _tcp() is { IsConnected: true } session ? session : null;

    private static long Pack(int tileX, int tileY) => ((long)tileX << 32) | (uint)tileY;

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
}
