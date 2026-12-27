// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Carbon.Abstractions.Social;
using Carbon.Contracts.Social.Friends.S2C;
using Carbon.Contracts.Social.GuildVault.S2C;
using Carbon.Contracts.Social.Guilds.S2C;
using Carbon.Host.Networking.Columns;
using Carbon.Items.Containers;
using Nalix.Abstractions.Networking;
using Nalix.Codec.Pooling;

namespace Carbon.Host.Networking.Sinks;

/// <summary>Friends, guilds (ADR-060) and the guild vault (ADR-085).</summary>
internal sealed class SocialOutboundSink : ISocialOutboundSink
{
    private readonly StreamSender _sender;

    public SocialOutboundSink(StreamSender sender) => _sender = sender ?? throw new ArgumentNullException(nameof(sender));

    /// <inheritdoc/>
    public void SendGuildVaultChangedEvent(ulong connectionId, GuildVaultView view)
    {
        ArgumentNullException.ThrowIfNull(view);
        if (_sender.TryResolveConnection(connectionId, out IConnection? conn) && conn is not null)
        {
            _ = DispatchGuildVaultChangedEventAsync(conn, view, _sender);
        }
    }

    /// <inheritdoc/>
    public void SendGuildVaultLogChangedEvent(ulong connectionId, IReadOnlyList<GuildVaultLogEntry> lines)
    {
        ArgumentNullException.ThrowIfNull(lines);
        if (_sender.TryResolveConnection(connectionId, out IConnection? conn) && conn is not null)
        {
            _ = DispatchGuildVaultLogChangedEventAsync(conn, lines, _sender);
        }
    }

    internal static void PopulateGuildVaultChangedEvent(GuildVaultChangedEvent pkt, GuildVaultView view)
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
        ItemColumns columns = ItemColumns.Create(count, freshness: true);
        for (int i = 0; i < count; i++)
        {
            (byte slot, ItemSlot item) = view.Slots[i];
            indices[i] = slot;
            columns.Set(i, item);
        }

        pkt.SlotIndices = indices;
        (pkt.ItemIds, pkt.Quantities, pkt.Durabilities) = (columns.ItemIds, columns.Quantities, columns.Durabilities);
        (pkt.UpgradeLevels, pkt.FreshnessSeconds) = (columns.UpgradeLevels, columns.FreshnessSeconds);
        (pkt.EnchantLines, pkt.EnchantCounts, pkt.Sockets) = (columns.EnchantLines, columns.EnchantCounts, columns.Sockets);
    }

    internal static void PopulateGuildVaultLogChangedEvent(GuildVaultLogChangedEvent pkt, IReadOnlyList<GuildVaultLogEntry> lines)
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

    private static async Task DispatchGuildVaultChangedEventAsync(IConnection connection, GuildVaultView view, StreamSender sender)
    {
        try
        {
            using PacketScope<GuildVaultChangedEvent> lease = PacketFactory<GuildVaultChangedEvent>.Acquire();
            PopulateGuildVaultChangedEvent(lease.Value, view);
            await StreamSender.WriteAsync(connection, lease.Value).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            sender.Report(nameof(GuildVaultChangedEvent), ex);
        }
    }

    private static async Task DispatchGuildVaultLogChangedEventAsync(IConnection connection, IReadOnlyList<GuildVaultLogEntry> lines, StreamSender sender)
    {
        try
        {
            using PacketScope<GuildVaultLogChangedEvent> lease = PacketFactory<GuildVaultLogChangedEvent>.Acquire();
            PopulateGuildVaultLogChangedEvent(lease.Value, lines);
            await StreamSender.WriteAsync(connection, lease.Value).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            sender.Report(nameof(GuildVaultLogChangedEvent), ex);
        }
    }

    /// <inheritdoc/>
    public void SendFriendListChangedEvent(ulong connectionId, FriendListView view)
    {
        ArgumentNullException.ThrowIfNull(view);
        if (_sender.TryResolveConnection(connectionId, out IConnection? conn) && conn is not null)
        {
            _ = DispatchFriendListChangedEventAsync(conn, view, _sender);
        }
    }

    /// <inheritdoc/>
    public void SendFriendPresenceChangedEvent(
        ReadOnlySpan<ulong> recipientConnectionIds,
        string name,
        bool online,
        ulong power,
        byte classId,
        long lastOnlineUnixSeconds)
    {
        if (_sender.TryCollectTargets(recipientConnectionIds, out List<IConnection>? targets))
        {
            _ = DispatchFriendPresenceChangedEventAsync(targets!, name, online, power, classId, lastOnlineUnixSeconds, _sender);
        }
    }

    /// <inheritdoc/>
    public void SendGuildChangedEvent(ulong connectionId, GuildInfoView info)
    {
        ArgumentNullException.ThrowIfNull(info);
        if (_sender.TryResolveConnection(connectionId, out IConnection? conn) && conn is not null)
        {
            _ = DispatchGuildChangedEventAsync(conn, info, _sender);
        }
    }

    /// <inheritdoc/>
    public void SendGuildTags(ReadOnlySpan<ulong> recipientConnectionIds, bool replace, string[] names, string[] tags)
    {
        if (_sender.TryCollectTargets(recipientConnectionIds, out List<IConnection>? targets))
        {
            _ = DispatchGuildTagsAsync(targets!, replace, names, tags, _sender);
        }
    }

    /// <inheritdoc/>
    public void SendGuildDirectory(ulong connectionId, GuildDirectoryView view)
    {
        ArgumentNullException.ThrowIfNull(view);
        if (_sender.TryResolveConnection(connectionId, out IConnection? conn) && conn is not null)
        {
            _ = DispatchGuildDirectoryAsync(conn, view, _sender);
        }
    }

    /// <inheritdoc/>
    public void SendGuildApplications(ReadOnlySpan<ulong> recipientConnectionIds, GuildApplicationsView view)
    {
        ArgumentNullException.ThrowIfNull(view);
        if (_sender.TryCollectTargets(recipientConnectionIds, out List<IConnection>? targets))
        {
            _ = DispatchGuildApplicationsAsync(targets!, view, _sender);
        }
    }

    private static async Task DispatchFriendListChangedEventAsync(IConnection connection, FriendListView view, StreamSender sender)
    {
        try
        {
            using PacketScope<FriendListChangedEvent> lease = PacketFactory<FriendListChangedEvent>.Acquire();
            FriendListChangedEvent pkt = lease.Value;
            pkt.Names = view.Names ?? [];
            pkt.Online = view.Online ?? [];
            pkt.Powers = view.Powers ?? [];
            pkt.ClassIds = view.ClassIds ?? [];
            pkt.LastOnlineUnixSeconds = view.LastOnlineUnixSeconds ?? [];
            await StreamSender.WriteAsync(connection, pkt).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            sender.Report(nameof(FriendListChangedEvent), ex);
        }
    }

    private static async Task DispatchFriendPresenceChangedEventAsync(
        List<IConnection> targets,
        string name,
        bool online,
        ulong power,
        byte classId,
        long lastOnlineUnixSeconds,
        StreamSender sender)
    {
        try
        {
            using PacketScope<FriendPresenceChangedEvent> lease = PacketFactory<FriendPresenceChangedEvent>.Acquire();
            FriendPresenceChangedEvent pkt = lease.Value;
            pkt.Name = name ?? string.Empty;
            pkt.Online = online;
            pkt.Power = power;
            pkt.ClassId = classId;
            pkt.LastOnlineUnixSeconds = lastOnlineUnixSeconds;
            await sender.BroadcastAsync(targets, pkt, nameof(FriendPresenceChangedEvent)).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            sender.Report(nameof(FriendPresenceChangedEvent), ex);
        }
        finally
        {
            StreamSender.Release(targets);
        }
    }

    private static async Task DispatchGuildChangedEventAsync(IConnection connection, GuildInfoView info, StreamSender sender)
    {
        try
        {
            using PacketScope<GuildChangedEvent> lease = PacketFactory<GuildChangedEvent>.Acquire();
            GuildChangedEvent pkt = lease.Value;
            pkt.Name = info.Name;
            pkt.Tag = info.Tag;
            pkt.MyRank = info.MyRank;
            pkt.MemberNames = info.MemberNames;
            pkt.MemberRanks = info.MemberRanks;
            pkt.MemberOnline = info.MemberOnline;
            pkt.CreateCostGold = info.CreateCostGold;
            pkt.MemberPowers = info.MemberPowers;
            pkt.MemberClassIds = info.MemberClassIds;
            pkt.MemberLastOnlineUnixSeconds = info.MemberLastOnlineUnixSeconds;
            pkt.CreatedUnixSeconds = info.CreatedUnixSeconds;
            pkt.Notice = info.Notice;
            pkt.LeaderboardRank = info.LeaderboardRank;
            pkt.TotalPower = info.TotalPower;
            await StreamSender.WriteAsync(connection, pkt).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            sender.Report(nameof(GuildChangedEvent), ex);
        }
    }

    private static async Task DispatchGuildDirectoryAsync(IConnection connection, GuildDirectoryView view, StreamSender sender)
    {
        try
        {
            using PacketScope<GuildDirectoryChangedEvent> lease = PacketFactory<GuildDirectoryChangedEvent>.Acquire();
            GuildDirectoryChangedEvent pkt = lease.Value;
            pkt.Page = view.Page;
            pkt.TotalGuilds = view.TotalGuilds;
            pkt.TotalAllGuilds = view.TotalAllGuilds;
            pkt.Sort = view.Sort;
            pkt.Ranks = view.Ranks;
            pkt.Names = view.Names;
            pkt.Tags = view.Tags;
            pkt.LeaderNames = view.LeaderNames;
            pkt.MemberCounts = view.MemberCounts;
            pkt.OnlineCounts = view.OnlineCounts;
            pkt.MaxMembers = view.MaxMembers;
            pkt.TotalPowers = view.TotalPowers;
            pkt.AveragePowers = view.AveragePowers;
            pkt.CreatedUnixSeconds = view.CreatedUnixSeconds;
            pkt.Notices = view.Notices;
            pkt.AppliedGuildTags = view.AppliedGuildTags;
            pkt.Renowns = view.Renowns;
            await StreamSender.WriteAsync(connection, pkt).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            sender.Report(nameof(GuildDirectoryChangedEvent), ex);
        }
    }

    private static async Task DispatchGuildApplicationsAsync(List<IConnection> targets, GuildApplicationsView view, StreamSender sender)
    {
        try
        {
            using PacketScope<GuildApplicationsChangedEvent> lease = PacketFactory<GuildApplicationsChangedEvent>.Acquire();
            GuildApplicationsChangedEvent pkt = lease.Value;
            pkt.ApplicantNames = view.ApplicantNames;
            pkt.ApplicantPowers = view.ApplicantPowers;
            pkt.ApplicantClassIds = view.ApplicantClassIds;
            pkt.ApplicantOnline = view.ApplicantOnline;
            pkt.AppliedUnixSeconds = view.AppliedUnixSeconds;
            await sender.BroadcastAsync(targets, pkt, nameof(GuildApplicationsChangedEvent)).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            sender.Report(nameof(GuildApplicationsChangedEvent), ex);
        }
        finally
        {
            StreamSender.Release(targets);
        }
    }

    private static async Task DispatchGuildTagsAsync(List<IConnection> targets, bool replace, string[] names, string[] tags, StreamSender sender)
    {
        try
        {
            using PacketScope<GuildTagsChangedEvent> lease = PacketFactory<GuildTagsChangedEvent>.Acquire();
            lease.Value.Replace = replace;
            lease.Value.Names = names ?? [];
            lease.Value.Tags = tags ?? [];
            await sender.BroadcastAsync(targets, lease.Value, nameof(GuildTagsChangedEvent)).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            sender.Report(nameof(GuildTagsChangedEvent), ex);
        }
        finally
        {
            StreamSender.Release(targets);
        }
    }
}
