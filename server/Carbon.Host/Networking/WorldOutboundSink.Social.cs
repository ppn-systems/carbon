// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Carbon.Abstractions.Social;
using Carbon.Contracts.Social.S2C;
using Microsoft.Extensions.Logging;
using Nalix.Abstractions.Networking;
using Nalix.Codec.Pooling;
using Nalix.Framework.Memory.Pools;

namespace Carbon.Host.Networking;

// Friends and guilds (ADR-060): one pooled packet per send, shared by every recipient of that send.
internal sealed partial class WorldOutboundSink : ISocialOutboundSink
{
    /// <inheritdoc/>
    public void SendFriendList(ulong connectionId, FriendListView view)
    {
        ArgumentNullException.ThrowIfNull(view);
        if (this.TryResolveConnection(connectionId, out IConnection? conn) && conn is not null)
        {
            _ = DispatchFriendListAsync(conn, view, _logger);
        }
    }

    /// <inheritdoc/>
    public void SendFriendPresence(
        ReadOnlySpan<ulong> recipientConnectionIds,
        string name,
        bool online,
        ulong power,
        byte classId,
        long lastOnlineUnixSeconds)
    {
        if (this.TryCollectStreamTargets(recipientConnectionIds, out List<IConnection>? targets))
        {
            _ = DispatchFriendPresenceAsync(targets!, name, online, power, classId, lastOnlineUnixSeconds, _logger);
        }
    }

    /// <inheritdoc/>
    public void SendGuildInfo(ulong connectionId, GuildInfoView info)
    {
        ArgumentNullException.ThrowIfNull(info);
        if (this.TryResolveConnection(connectionId, out IConnection? conn) && conn is not null)
        {
            _ = DispatchGuildInfoAsync(conn, info, _logger);
        }
    }

    /// <inheritdoc/>
    public void SendGuildTags(ReadOnlySpan<ulong> recipientConnectionIds, bool replace, string[] names, string[] tags)
    {
        if (this.TryCollectStreamTargets(recipientConnectionIds, out List<IConnection>? targets))
        {
            _ = DispatchGuildTagsAsync(targets!, replace, names, tags, _logger);
        }
    }

    /// <inheritdoc/>
    public void SendGuildDirectory(ulong connectionId, GuildDirectoryView view)
    {
        ArgumentNullException.ThrowIfNull(view);
        if (this.TryResolveConnection(connectionId, out IConnection? conn) && conn is not null)
        {
            _ = DispatchGuildDirectoryAsync(conn, view, _logger);
        }
    }

    /// <inheritdoc/>
    public void SendGuildApplications(ReadOnlySpan<ulong> recipientConnectionIds, GuildApplicationsView view)
    {
        ArgumentNullException.ThrowIfNull(view);
        if (this.TryCollectStreamTargets(recipientConnectionIds, out List<IConnection>? targets))
        {
            _ = DispatchGuildApplicationsAsync(targets!, view, _logger);
        }
    }

    private static async Task DispatchFriendListAsync(IConnection connection, FriendListView view, ILogger logger)
    {
        try
        {
            using PacketScope<FriendList> lease = PacketFactory<FriendList>.Acquire();
            FriendList pkt = lease.Value;
            pkt.Names = view.Names ?? [];
            pkt.Online = view.Online ?? [];
            pkt.Powers = view.Powers ?? [];
            pkt.ClassIds = view.ClassIds ?? [];
            pkt.LastOnlineUnixSeconds = view.LastOnlineUnixSeconds ?? [];
            await SendStreamAsync(connection, pkt).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            LogSendFailure(logger, nameof(FriendList), ex);
        }
    }

    private static async Task DispatchFriendPresenceAsync(
        List<IConnection> targets,
        string name,
        bool online,
        ulong power,
        byte classId,
        long lastOnlineUnixSeconds,
        ILogger logger)
    {
        try
        {
            using PacketScope<FriendPresence> lease = PacketFactory<FriendPresence>.Acquire();
            FriendPresence pkt = lease.Value;
            pkt.Name = name ?? string.Empty;
            pkt.Online = online;
            pkt.Power = power;
            pkt.ClassId = classId;
            pkt.LastOnlineUnixSeconds = lastOnlineUnixSeconds;
            await BroadcastToTargetsAsync(targets, pkt, nameof(FriendPresence), logger).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            LogSendFailure(logger, nameof(FriendPresence), ex);
        }
        finally
        {
            ListPool<IConnection>.Instance.Return(targets);
        }
    }

    private static async Task DispatchGuildInfoAsync(IConnection connection, GuildInfoView info, ILogger logger)
    {
        try
        {
            using PacketScope<GuildInfo> lease = PacketFactory<GuildInfo>.Acquire();
            GuildInfo pkt = lease.Value;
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
            await SendStreamAsync(connection, pkt).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            LogSendFailure(logger, nameof(GuildInfo), ex);
        }
    }

    private static async Task DispatchGuildDirectoryAsync(IConnection connection, GuildDirectoryView view, ILogger logger)
    {
        try
        {
            using PacketScope<GuildDirectorySync> lease = PacketFactory<GuildDirectorySync>.Acquire();
            GuildDirectorySync pkt = lease.Value;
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
            await SendStreamAsync(connection, pkt).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            LogSendFailure(logger, nameof(GuildDirectorySync), ex);
        }
    }

    private static async Task DispatchGuildApplicationsAsync(List<IConnection> targets, GuildApplicationsView view, ILogger logger)
    {
        try
        {
            using PacketScope<GuildApplicationsSync> lease = PacketFactory<GuildApplicationsSync>.Acquire();
            GuildApplicationsSync pkt = lease.Value;
            pkt.ApplicantNames = view.ApplicantNames;
            pkt.ApplicantPowers = view.ApplicantPowers;
            pkt.ApplicantClassIds = view.ApplicantClassIds;
            pkt.ApplicantOnline = view.ApplicantOnline;
            pkt.AppliedUnixSeconds = view.AppliedUnixSeconds;
            await BroadcastToTargetsAsync(targets, pkt, nameof(GuildApplicationsSync), logger).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            LogSendFailure(logger, nameof(GuildApplicationsSync), ex);
        }
        finally
        {
            ListPool<IConnection>.Instance.Return(targets);
        }
    }

    private static async Task DispatchGuildTagsAsync(List<IConnection> targets, bool replace, string[] names, string[] tags, ILogger logger)
    {
        try
        {
            using PacketScope<GuildTagSync> lease = PacketFactory<GuildTagSync>.Acquire();
            lease.Value.Replace = replace;
            lease.Value.Names = names ?? [];
            lease.Value.Tags = tags ?? [];
            await BroadcastToTargetsAsync(targets, lease.Value, nameof(GuildTagSync), logger).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            LogSendFailure(logger, nameof(GuildTagSync), ex);
        }
        finally
        {
            ListPool<IConnection>.Instance.Return(targets);
        }
    }
}
