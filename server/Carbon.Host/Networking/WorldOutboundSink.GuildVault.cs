// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Carbon.Abstractions.Social;
using Carbon.Contracts.Social.S2C;
using Carbon.Items.Containers;
using Microsoft.Extensions.Logging;
using Nalix.Abstractions.Networking;
using Nalix.Codec.Pooling;

namespace Carbon.Host.Networking;

// Guild vault (ADR-085): one pooled packet per recipient.
internal sealed partial class WorldOutboundSink
{
    /// <inheritdoc/>
    public void SendGuildVaultStatus(ulong connectionId, GuildVaultView view)
    {
        ArgumentNullException.ThrowIfNull(view);
        if (this.TryResolveConnection(connectionId, out IConnection? conn) && conn is not null)
        {
            _ = DispatchGuildVaultStatusAsync(conn, view, _logger);
        }
    }

    /// <inheritdoc/>
    public void SendGuildVaultLog(ulong connectionId, IReadOnlyList<GuildVaultLogEntry> lines)
    {
        ArgumentNullException.ThrowIfNull(lines);
        if (this.TryResolveConnection(connectionId, out IConnection? conn) && conn is not null)
        {
            _ = DispatchGuildVaultLogAsync(conn, lines, _logger);
        }
    }

    internal static void PopulateGuildVaultStatus(GuildVaultStatus pkt, GuildVaultView view)
    {
        pkt.Result = view.Result;
        pkt.Action = view.Action;
        pkt.Level = view.Level;
        pkt.SlotCount = view.SlotCount;
        pkt.Donated = view.Donated;
        pkt.LevelGold = view.LevelGold;
        pkt.NextLevelGold = view.NextLevelGold;
        pkt.WithdrawalsLeft = view.WithdrawalsLeft;

        int count = view.Slots.Count;
        byte[] indices = new byte[count];
        ushort[] items = new ushort[count];
        int[] quantities = new int[count];
        float[] durabilities = new float[count];
        byte[] upgrades = new byte[count];
        float[] freshness = new float[count];
        ulong[] lines = new ulong[count];
        byte[] counts = new byte[count];
        ushort[] sockets = new ushort[count];
        for (int i = 0; i < count; i++)
        {
            (byte slot, ItemSlot item) = view.Slots[i];
            indices[i] = slot;
            items[i] = (ushort)item.ItemId;
            quantities[i] = item.Quantity;
            durabilities[i] = item.Durability;
            upgrades[i] = item.UpgradeLevel;
            freshness[i] = item.FreshnessSeconds;
            lines[i] = item.Enchantments.PackedLines;
            counts[i] = item.Enchantments.AppliedCount;
            sockets[i] = item.Sockets.Packed;
        }

        pkt.SlotIndices = indices;
        pkt.ItemIds = items;
        pkt.Quantities = quantities;
        pkt.Durabilities = durabilities;
        pkt.UpgradeLevels = upgrades;
        pkt.FreshnessSeconds = freshness;
        pkt.EnchantLines = lines;
        pkt.EnchantCounts = counts;
        pkt.Sockets = sockets;
    }

    internal static void PopulateGuildVaultLog(GuildVaultLog pkt, IReadOnlyList<GuildVaultLogEntry> lines)
    {
        int count = lines.Count;
        string[] names = new string[count];
        byte[] kinds = new byte[count];
        ushort[] items = new ushort[count];
        long[] amounts = new long[count];
        long[] times = new long[count];
        for (int i = 0; i < count; i++)
        {
            GuildVaultLogEntry line = lines[i];
            names[i] = line.CharacterName;
            kinds[i] = (byte)line.Kind;
            items[i] = line.ItemId;
            amounts[i] = line.Amount;
            times[i] = line.AtUnixMs / 1000L;
        }

        pkt.Names = names;
        pkt.Kinds = kinds;
        pkt.ItemIds = items;
        pkt.Amounts = amounts;
        pkt.UnixSeconds = times;
    }

    private static async Task DispatchGuildVaultStatusAsync(IConnection connection, GuildVaultView view, ILogger logger)
    {
        try
        {
            using PacketScope<GuildVaultStatus> lease = PacketFactory<GuildVaultStatus>.Acquire();
            PopulateGuildVaultStatus(lease.Value, view);
            await SendStreamAsync(connection, lease.Value).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            LogSendFailure(logger, nameof(GuildVaultStatus), ex);
        }
    }

    private static async Task DispatchGuildVaultLogAsync(IConnection connection, IReadOnlyList<GuildVaultLogEntry> lines, ILogger logger)
    {
        try
        {
            using PacketScope<GuildVaultLog> lease = PacketFactory<GuildVaultLog>.Acquire();
            PopulateGuildVaultLog(lease.Value, lines);
            await SendStreamAsync(connection, lease.Value).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            LogSendFailure(logger, nameof(GuildVaultLog), ex);
        }
    }
}
