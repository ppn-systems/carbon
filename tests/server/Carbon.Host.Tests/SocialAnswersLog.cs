// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Chat;
using Carbon.Abstractions.Social;
using Carbon.Contracts.Social.Chat;
using Carbon.Contracts.Social.Friends;
using Carbon.Contracts.Social.Guilds;
using Carbon.Contracts.Social.Notices;

namespace Carbon.Host.Tests;

/// <summary>
/// Every notice, packet and store write of the social side, as text and in the order they happen. Names stand for
/// connections and ids.
/// </summary>
internal sealed class SocialAnswersLog : ISocialOutboundSink, IChatOutboundSink, ISocialStoreDouble
{
    private readonly Dictionary<ulong, string> _connections = [];
    private readonly Dictionary<Guid, string> _characters = [];
    private readonly Dictionary<Guid, string> _guilds = [];
    private readonly List<string> _lines = [];
    private readonly InMemorySocialStore _rows = new();

    /// <summary>The offers raised since the last <see cref="Clear"/>: who got one and its number.</summary>
    public List<(ulong Connection, uint Offer)> Offers { get; } = [];

    public bool FailFriendReads { get; set; }

    public IReadOnlyList<string> Lines => _lines;

    public void Name(ulong connection, string name) => _connections[connection] = name;

    public void NameCharacter(Guid id, string name) => _characters[id] = name;

    public void Clear()
    {
        _lines.Clear();
        this.Offers.Clear();
    }

    /// <summary>Fills the store without writing lines.</summary>
    public async Task SeedAsync(GuildRecord guild)
    {
        _guilds[guild.GuildId] = guild.Name;
        await _rows.SaveGuildAsync(guild).ConfigureAwait(false);
    }

    public Task SeedAsync(GuildApplicationRecord application) => _rows.UpsertGuildApplicationAsync(application);

    public Task SeedAsync(FriendRecord a, FriendRecord b) => _rows.AddFriendshipAsync(a, b);

    public void SendSystemNoticeEvent(ReadOnlySpan<ulong> recipientConnectionIds, SystemNoticeKind kind, string[] args, uint noticeId)
    {
        if (noticeId != 0U)
        {
            foreach (ulong connection in recipientConnectionIds)
            {
                this.Offers.Add((connection, noticeId));
            }
        }

        this.Add($"{(noticeId == 0U ? "notice" : "offer")} [{this.To(recipientConnectionIds)}] {kind}({string.Join(',', args)})");
    }

    public void SendChatMessageEvent(ReadOnlySpan<ulong> recipientConnectionIds, ChatChannel channel, ulong senderId, string senderName, string text, bool isOutgoing)
    {
    }

    public void SendChatSettingsChangedEvent(ulong connectionId, ushort worldFeeDiamonds)
    {
    }

    public void SendBlockedListChangedEvent(ulong connectionId, string[] names)
    {
    }

    public void SendFriendListChangedEvent(ulong connectionId, FriendListView view) =>
        this.Add($"friends [{this.To(connectionId)}] {Rows(view.Friends, static f => Friend(f, ":"))}");

    public void SendFriendPresenceChangedEvent(ReadOnlySpan<ulong> recipientConnectionIds, FriendWire shown) =>
        this.Add($"presence [{this.To(recipientConnectionIds)}] {shown.Name} {(shown.IsOnline ? "on" : "off")} {shown.Power} {(byte)shown.ClassId} {shown.LastOnlineAtUnixMs / 1000}");

    public void SendGuildChangedEvent(ulong connectionId, GuildInfoView info)
    {
        string members = Rows(
            info.Members,
            static m => $"{m.Name}:{m.Rank}:{(m.IsOnline ? 1 : 0)}:{m.Power}:{(byte)m.ClassId}:{m.LastOnlineAtUnixMs / 1000}");
        this.Add(info.Name.Length == 0
            ? $"info [{this.To(connectionId)}] none cost={info.CreateCostGold}"
            : $"info [{this.To(connectionId)}] {info.Name}/{info.Tag} {info.MyRank} cost={info.CreateCostGold} created={info.CreatedAtUnixMs / 1000} "
                + $"rank={info.LeaderboardRank} total={info.TotalPower} notice='{info.Notice}' {members}");
    }

    public void SendGuildTags(ReadOnlySpan<ulong> recipientConnectionIds, bool replace, GuildTagWire[] tags) =>
        this.Add($"tags [{this.To(recipientConnectionIds)}]{(replace ? " replace" : string.Empty)} {Rows(tags, static t => $"{t.Name}={t.Tag}")}");

    public void SendGuildDirectory(ulong connectionId, GuildDirectoryView view)
    {
        string rows = Rows(
            view.Guilds,
            static g => $"{g.Rank}.{g.Name}/{g.Tag} {g.LeaderName} {g.MemberCount}/{g.MaxMembers} on={g.OnlineCount} "
                + $"total={g.TotalPower} avg={g.AveragePower} created={g.CreatedAtUnixMs / 1000} notice='{g.Notice}' renown={g.Renown}");
        this.Add($"directory [{this.To(connectionId)}] page={view.Page} matching={view.TotalGuilds} all={view.TotalAllGuilds} sort={view.Sort} applied={string.Join('+', view.AppliedGuildTags)} {rows}");
    }

    public void SendGuildApplications(ReadOnlySpan<ulong> recipientConnectionIds, GuildApplicationsView view) =>
        this.Add($"applications [{this.To(recipientConnectionIds)}] " + Rows(
            view.Applicants,
            static a => $"{a.Name}:{a.Power}:{(byte)a.ClassId}:{(a.IsOnline ? 1 : 0)}:{a.AppliedAtUnixMs / 1000}"));

    public void SendGuildVaultChangedEvent(ulong connectionId, GuildVaultView view) => this.Add($"vault [{this.To(connectionId)}] {view.Action} {view.Result}");

    public void SendGuildVaultLogChangedEvent(ulong connectionId, IReadOnlyList<GuildVaultLogEntry> lines) => this.Add($"vault log [{this.To(connectionId)}] {lines.Count}");

    public Task<IReadOnlyList<FriendRecord>> LoadFriendsAsync(Guid characterId, CancellationToken ct = default) =>
        this.FailFriendReads ? Task.FromException<IReadOnlyList<FriendRecord>>(new IOException("away")) : _rows.LoadFriendsAsync(characterId, ct);

    public Task AddFriendshipAsync(FriendRecord a, FriendRecord b, CancellationToken ct = default)
    {
        this.Add($"store friendship {a.FriendName}:{a.Power}:{a.ClassId}:{a.LastOnlineUnixSeconds} {b.FriendName}:{b.Power}:{b.ClassId}:{b.LastOnlineUnixSeconds}");
        return _rows.AddFriendshipAsync(a, b, ct);
    }

    public Task RemoveFriendshipAsync(Guid a, Guid b, CancellationToken ct = default)
    {
        this.Add($"store unfriend {this.Who(a)} {this.Who(b)}");
        return _rows.RemoveFriendshipAsync(a, b, ct);
    }

    public Task<IReadOnlyList<GuildRecord>> LoadGuildsAsync(CancellationToken ct = default) => _rows.LoadGuildsAsync(ct);

    public Task SaveGuildAsync(GuildRecord guild, CancellationToken ct = default)
    {
        _guilds[guild.GuildId] = guild.Name;
        string members = string.Join(
            ',', guild.Members.Select(m => $"{m.Name}:{m.Rank}:{m.Power}:{m.ClassId}:{m.LastOnlineUnixSeconds}:{m.JoinedUnixSeconds}"));
        this.Add($"store guild {guild.Name}/{guild.Tag} created={guild.CreatedUtc.ToUnixTimeSeconds()} renown={guild.Renown} notice='{guild.Notice}' {members}");
        return _rows.SaveGuildAsync(guild, ct);
    }

    public Task DeleteGuildAsync(Guid guildId, CancellationToken ct = default)
    {
        this.Add($"store delete guild {this.Guild(guildId)}");
        return _rows.DeleteGuildAsync(guildId, ct);
    }

    public Task<IReadOnlyList<GuildApplicationRecord>> LoadGuildApplicationsAsync(CancellationToken ct = default) => _rows.LoadGuildApplicationsAsync(ct);

    public Task UpsertGuildApplicationAsync(GuildApplicationRecord application, CancellationToken ct = default)
    {
        this.Add($"store application {application.CharacterName} to {this.Guild(application.GuildId)} "
            + $"{application.CreatedUtc.ToUnixTimeSeconds()} {application.Power} {application.ClassId}");
        return _rows.UpsertGuildApplicationAsync(application, ct);
    }

    public Task DeleteGuildApplicationAsync(Guid guildId, Guid characterId, CancellationToken ct = default)
    {
        this.Add($"store delete application {this.Who(characterId)} to {this.Guild(guildId)}");
        return _rows.DeleteGuildApplicationAsync(guildId, characterId, ct);
    }

    public Task DeleteGuildApplicationsForCharacterAsync(Guid characterId, CancellationToken ct = default)
    {
        this.Add($"store delete applications of {this.Who(characterId)}");
        return _rows.DeleteGuildApplicationsForCharacterAsync(characterId, ct);
    }

    public void Add(string line) => _lines.Add(line);

    private static string Rows<T>(T[] rows, Func<T, string> row) => rows.Length == 0 ? "-" : string.Join(',', rows.Select(row));

    private static string Friend(FriendWire f, string gap) =>
        string.Join(gap, f.Name, f.IsOnline ? "1" : "0", f.Power.ToString(CultureInfo.InvariantCulture), ((byte)f.ClassId).ToString(CultureInfo.InvariantCulture), (f.LastOnlineAtUnixMs / 1000).ToString(CultureInfo.InvariantCulture));

    private string Who(Guid id) => _characters.GetValueOrDefault(id, "?");

    private string Guild(Guid id) => _guilds.GetValueOrDefault(id, "?");

    private string To(ulong connection) => _connections.GetValueOrDefault(connection, connection.ToString(CultureInfo.InvariantCulture));

    private string To(ReadOnlySpan<ulong> connections)
    {
        StringBuilder names = new();
        foreach (ulong connection in connections)
        {
            _ = names.Append(names.Length == 0 ? string.Empty : ",").Append(this.To(connection));
        }

        return names.ToString();
    }
}
