// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading.Tasks;
using Carbon.Abstractions.Social;
using Carbon.Application.Chat;
using Carbon.Contracts.Social;
using Carbon.Progression.Achievements;

namespace Carbon.Application.Social;

/// <summary>
/// Handles guild join applications: submit, cancel, accept, decline, and syncing applicant lists to officers (ADR-066).
/// </summary>
internal sealed class GuildApplicationCommands
{
    private readonly SocialState _state;
    private readonly SocialRules _rules;
    private readonly ISocialOutboundSink _sink;
    private readonly GuildCommands _guilds;
    private readonly GuildDirectoryQueries _directory;
    private readonly ApplicantLastSeen _lastSeen;
    private readonly TimeProvider _time;

    public GuildApplicationCommands(
        SocialState state,
        SocialRules rules,
        ISocialOutboundSink sink,
        GuildCommands guilds,
        GuildDirectoryQueries directory,
        ApplicantLastSeen lastSeen,
        TimeProvider time)
    {
        _state = state;
        _rules = rules;
        _sink = sink;
        _guilds = guilds;
        _directory = directory;
        _lastSeen = lastSeen;
        _time = time;
    }

    public void LoadApplications(IReadOnlyList<GuildApplicationRecord> applications)
    {
        ArgumentNullException.ThrowIfNull(applications);
        lock (_state.Gate)
        {
            for (int i = 0; i < applications.Count; i++)
            {
                GuildApplicationRecord app = applications[i];
                if (_state.Guilds.ContainsKey(app.GuildId) && !_state.GuildOf.ContainsKey(app.CharacterId))
                {
                    _state.AddApplicationLocked(app);
                }
            }
        }
    }

    public async ValueTask ApplyAsync(ulong connectionId, string? guildTag)
    {
        string tag = (guildTag ?? string.Empty).Trim().ToUpperInvariant();
        if (tag.Length == 0)
        {
            await _state.RefuseAsync(connectionId, SystemNoticeKind.NotInGuild).ConfigureAwait(false);
            return;
        }

        string guildName;
        string applicantName;
        List<ulong> officers = [];
        GuildApplicationsView officerView;
        GuildDirectoryView refreshedDirectory;
        lock (_state.Gate)
        {
            if (!_state.ByConnection.TryGetValue(connectionId, out SocialMember? me))
            {
                return;
            }

            if (_state.GuildOf.ContainsKey(me.CharacterId) || _state.Founding.Contains(me.CharacterId))
            {
                _state.Notices.Notify(connectionId, SystemNoticeKind.AlreadyInGuild, me.Name);
                return;
            }

            if (!_state.GuildByTag.TryGetValue(tag, out Guild? guild))
            {
                _state.Notices.Notify(connectionId, SystemNoticeKind.NotInGuild);
                return;
            }

            if (guild.Members.Count >= SocialLimits.MaxGuildMembers)
            {
                _state.Notices.Notify(connectionId, SystemNoticeKind.GuildFull);
                return;
            }

            if (_state.ApplicationsByCharacter.TryGetValue(me.CharacterId, out HashSet<Guid>? myApps))
            {
                if (myApps.Contains(guild.Id))
                {
                    _state.Notices.Notify(connectionId, SystemNoticeKind.GuildApplicationExists, guild.Name);
                    return;
                }

                if (myApps.Count >= SocialLimits.MaxPendingApplicationsPerPlayer)
                {
                    _state.Notices.Notify(connectionId, SystemNoticeKind.GuildApplicationLimitReached, SocialLimits.MaxPendingApplicationsPerPlayer.ToString(CultureInfo.InvariantCulture));
                    return;
                }
            }

            if (_state.ApplicationsByGuild.TryGetValue(guild.Id, out List<GuildApplicationRecord>? guildApps) &&
                guildApps.Count >= SocialLimits.MaxGuildApplicationsPerGuild)
            {
                _state.Notices.Notify(connectionId, SystemNoticeKind.GuildApplicationLimitReached, SocialLimits.MaxGuildApplicationsPerGuild.ToString(CultureInfo.InvariantCulture));
                return;
            }

            if (!me.Requests.TryTake(_time.GetUtcNow(), _rules))
            {
                _state.Notices.Notify(connectionId, SystemNoticeKind.TooManyRequests);
                return;
            }

            GuildApplicationRecord record = new(guild.Id, me.CharacterId, me.Name, _time.GetUtcNow(), me.Power, me.ClassId);
            _state.AddApplicationLocked(record);
            _state.Saves.Enqueue(store => store.UpsertGuildApplicationAsync(record), record.GuildId, record.CharacterId);

            guildName = guild.Name;
            applicantName = me.Name;
            this.CollectOnlineOfficersLocked(guild, officers);
            officerView = this.BuildApplicationsViewLocked(guild);
            refreshedDirectory = _directory.BuildDirectoryViewLocked(me, me.LastDirectoryQuery, me.LastDirectorySort, me.LastDirectoryPage);
        }

        _state.Notices.Notify(connectionId, SystemNoticeKind.GuildApplicationSent, guildName);
        _sink.SendGuildDirectory(connectionId, refreshedDirectory);
        if (officers.Count > 0)
        {
            _guilds.NotifyAll(officers, SystemNoticeKind.GuildApplicationReceived, applicantName);
            _sink.SendGuildApplications(System.Runtime.InteropServices.CollectionsMarshal.AsSpan(officers), officerView);
        }

        await _state.DrainSavesAsync().ConfigureAwait(false);
    }

    public async ValueTask CancelAsync(ulong connectionId, string? guildTag)
    {
        string tag = (guildTag ?? string.Empty).Trim().ToUpperInvariant();
        if (tag.Length == 0)
        {
            await _state.RefuseAsync(connectionId, SystemNoticeKind.GuildApplicationNotFound).ConfigureAwait(false);
            return;
        }

        string guildName;
        List<ulong> officers = [];
        GuildApplicationsView officerView;
        GuildDirectoryView refreshedDirectory;
        lock (_state.Gate)
        {
            if (!_state.ByConnection.TryGetValue(connectionId, out SocialMember? me))
            {
                return;
            }

            if (!_state.GuildByTag.TryGetValue(tag, out Guild? guild) ||
                !_state.RemoveApplicationLocked(guild.Id, me.CharacterId))
            {
                _state.Notices.Notify(connectionId, SystemNoticeKind.GuildApplicationNotFound);
                return;
            }

            Guid guildId = guild.Id;
            Guid characterId = me.CharacterId;
            _state.Saves.Enqueue(store => store.DeleteGuildApplicationAsync(guildId, characterId), guildId, characterId);

            guildName = guild.Name;
            this.CollectOnlineOfficersLocked(guild, officers);
            officerView = this.BuildApplicationsViewLocked(guild);
            refreshedDirectory = _directory.BuildDirectoryViewLocked(me, me.LastDirectoryQuery, me.LastDirectorySort, me.LastDirectoryPage);
        }

        _state.Notices.Notify(connectionId, SystemNoticeKind.GuildApplicationCancelled, guildName);
        _sink.SendGuildDirectory(connectionId, refreshedDirectory);
        if (officers.Count > 0)
        {
            _sink.SendGuildApplications(System.Runtime.InteropServices.CollectionsMarshal.AsSpan(officers), officerView);
        }

        await _state.DrainSavesAsync().ConfigureAwait(false);
    }

    public ValueTask ReviewAsync(ulong connectionId, bool accept, string? targetName) =>
        accept ? this.AcceptAsync(connectionId, targetName) : this.DeclineAsync(connectionId, targetName);

    private async ValueTask DeclineAsync(ulong connectionId, string? targetName)
    {
        if (!ChatTextSanitizer.TryCleanName(targetName, ChatLimits.MaxNameLength, out string name))
        {
            await _state.RefuseAsync(connectionId, SystemNoticeKind.GuildApplicationNotFound).ConfigureAwait(false);
            return;
        }

        string guildName;
        ulong applicantConnection = 0UL;
        List<ulong> officers = [];
        GuildApplicationsView officerView;
        lock (_state.Gate)
        {
            if (!_state.ByConnection.TryGetValue(connectionId, out SocialMember? me))
            {
                return;
            }

            if (!_state.GuildOf.TryGetValue(me.CharacterId, out Guild? guild))
            {
                _state.Notices.Notify(connectionId, SystemNoticeKind.NotInGuild);
                return;
            }

            if (!GuildPermissions.CanManageApplications(guild.RankOf(me.CharacterId)))
            {
                _state.Notices.Notify(connectionId, SystemNoticeKind.GuildPermissionDenied);
                return;
            }

            GuildApplicationRecord? app = this.FindApplicationLocked(guild.Id, name);
            if (app is null)
            {
                _state.Notices.Notify(connectionId, SystemNoticeKind.GuildApplicationNotFound);
                return;
            }

            _ = _state.RemoveApplicationLocked(guild.Id, app.CharacterId);
            Guid gid = guild.Id;
            Guid cid = app.CharacterId;
            _state.Saves.Enqueue(store => store.DeleteGuildApplicationAsync(gid, cid), gid, cid);

            guildName = guild.Name;
            if (_state.ById.TryGetValue(app.CharacterId, out SocialMember? onlineDeclined))
            {
                applicantConnection = onlineDeclined.ConnectionId;
            }

            this.CollectOnlineOfficersLocked(guild, officers);
            officerView = this.BuildApplicationsViewLocked(guild);
        }

        if (applicantConnection != 0UL)
        {
            _state.Notices.Notify(applicantConnection, SystemNoticeKind.GuildApplicationDeclined, guildName);
        }

        if (officers.Count > 0)
        {
            _sink.SendGuildApplications(System.Runtime.InteropServices.CollectionsMarshal.AsSpan(officers), officerView);
        }

        await _state.DrainSavesAsync().ConfigureAwait(false);
    }

    private async ValueTask AcceptAsync(ulong connectionId, string? targetName)
    {
        if (!ChatTextSanitizer.TryCleanName(targetName, ChatLimits.MaxNameLength, out string name))
        {
            await _state.RefuseAsync(connectionId, SystemNoticeKind.GuildApplicationNotFound).ConfigureAwait(false);
            return;
        }

        Guild guild;
        string applicantName;
        ulong applicantConnection = 0UL;
        bool joined = false;
        List<ulong> members = [];
        List<ulong> officers = [];
        List<ulong> everyone = [];
        GuildApplicationsView officerView;
        List<(ulong[] Officers, GuildApplicationsView View)> extraUpdates = [];

        // Read before the lock, which no store call runs under.
        Guid? applicantId = this.FindApplicantId(connectionId, name);
        long seen = applicantId is Guid id ? await _lastSeen.ReadUnixSecondsAsync(id).ConfigureAwait(false) : 0L;

        lock (_state.Gate)
        {
            if (!_state.ByConnection.TryGetValue(connectionId, out SocialMember? me))
            {
                return;
            }

            if (!_state.GuildOf.TryGetValue(me.CharacterId, out Guild? own))
            {
                _state.Notices.Notify(connectionId, SystemNoticeKind.NotInGuild);
                return;
            }

            guild = own;
            if (!GuildPermissions.CanManageApplications(guild.RankOf(me.CharacterId)))
            {
                _state.Notices.Notify(connectionId, SystemNoticeKind.GuildPermissionDenied);
                return;
            }

            GuildApplicationRecord? app = this.FindApplicationLocked(guild.Id, name);
            if (app is null)
            {
                _state.Notices.Notify(connectionId, SystemNoticeKind.GuildApplicationNotFound);
                return;
            }

            if (_state.GuildOf.ContainsKey(app.CharacterId) || _state.Founding.Contains(app.CharacterId))
            {
                _ = _state.RemoveApplicationLocked(guild.Id, app.CharacterId);
                Guid gid = guild.Id;
                Guid cid = app.CharacterId;
                _state.Saves.Enqueue(store => store.DeleteGuildApplicationAsync(gid, cid), gid, cid);
                _state.Notices.Notify(connectionId, SystemNoticeKind.AlreadyInGuild, app.CharacterName);
                applicantName = app.CharacterName;
                this.CollectOnlineOfficersLocked(guild, officers);
                officerView = this.BuildApplicationsViewLocked(guild);
            }
            else if (guild.Members.Count >= SocialLimits.MaxGuildMembers)
            {
                _state.Notices.Notify(connectionId, SystemNoticeKind.GuildFull);
                return;
            }
            else
            {
                ulong appPower = app.Power;
                byte appClassId = app.ClassId;
                string resolvedName = app.CharacterName;
                long lastOnline = app.CharacterId == applicantId && seen > 0L ? seen : app.CreatedUtc.ToUnixTimeSeconds();
                if (_state.ById.TryGetValue(app.CharacterId, out SocialMember? onlineApplicant))
                {
                    applicantConnection = onlineApplicant.ConnectionId;
                    appPower = onlineApplicant.Power;
                    appClassId = onlineApplicant.ClassId;
                    resolvedName = onlineApplicant.Name;
                    lastOnline = 0L;
                }

                guild.Members.Add(new GuildMemberRecord(app.CharacterId, resolvedName, GuildRank.Member, appPower, appClassId, lastOnline, _time.GetUtcNow().ToUnixTimeSeconds()));
                _state.GuildOf[app.CharacterId] = guild;
                _state.Achievements?.Reach(app.CharacterId, AchievementCounter.GuildJoined, 1U);
                HashSet<Guid> touchedGuildIds = [];
                _state.ClearApplicationsForCharacterLocked(app.CharacterId, touchedGuildIds);
                GuildRecord guildRecord = guild.ToRecord();
                _state.Saves.EnqueueGuild(guildRecord);

                joined = true;
                applicantName = resolvedName;
                _guilds.CollectOnlineMembersLocked(guild, members);
                everyone.AddRange(_state.ByConnection.Keys);
                this.CollectOnlineOfficersLocked(guild, officers);
                officerView = this.BuildApplicationsViewLocked(guild);

                foreach (Guid otherGuildId in touchedGuildIds)
                {
                    if (otherGuildId != guild.Id && _state.Guilds.TryGetValue(otherGuildId, out Guild? otherGuild))
                    {
                        List<ulong> otherOfficers = [];
                        this.CollectOnlineOfficersLocked(otherGuild, otherOfficers);
                        if (otherOfficers.Count > 0)
                        {
                            extraUpdates.Add(([.. otherOfficers], this.BuildApplicationsViewLocked(otherGuild)));
                        }
                    }
                }
            }
        }

        if (joined)
        {
            _guilds.NotifyAll(members, SystemNoticeKind.GuildJoined, applicantName);
            if (applicantConnection != 0UL)
            {
                _state.Notices.Notify(applicantConnection, SystemNoticeKind.GuildApplicationAccepted, guild.Name);
            }

            _guilds.SendGuildInfo(guild);
            _guilds.SendTags(everyone, applicantName, guild.Tag);
        }

        if (officers.Count > 0)
        {
            _sink.SendGuildApplications(System.Runtime.InteropServices.CollectionsMarshal.AsSpan(officers), officerView);
        }

        for (int i = 0; i < extraUpdates.Count; i++)
        {
            _sink.SendGuildApplications(extraUpdates[i].Officers, extraUpdates[i].View);
        }

        await _state.DrainSavesAsync().ConfigureAwait(false);
    }

    public GuildApplicationsView BuildApplicationsViewLocked(Guild guild)
    {
        if (!_state.ApplicationsByGuild.TryGetValue(guild.Id, out List<GuildApplicationRecord>? list) || list.Count == 0)
        {
            return EmptyApplicationsView();
        }

        List<GuildApplicationRecord> sorted = [.. list];
        sorted.Sort(static (a, b) => b.CreatedUtc.CompareTo(a.CreatedUtc));

        int n = sorted.Count;
        string[] names = new string[n];
        ulong[] powers = new ulong[n];
        byte[] classes = new byte[n];
        byte[] online = new byte[n];
        long[] appliedAt = new long[n];
        for (int i = 0; i < n; i++)
        {
            GuildApplicationRecord app = sorted[i];
            names[i] = app.CharacterName;
            appliedAt[i] = app.CreatedUtc.ToUnixTimeSeconds();
            if (_state.ById.TryGetValue(app.CharacterId, out SocialMember? onlineMember))
            {
                online[i] = 1;
                powers[i] = onlineMember.Power;
                classes[i] = onlineMember.ClassId;
            }
            else
            {
                online[i] = 0;
                powers[i] = app.Power;
                classes[i] = app.ClassId;
            }
        }

        return new GuildApplicationsView(names, powers, classes, online, appliedAt);
    }

    public void CollectOnlineOfficersLocked(Guild guild, List<ulong> output)
    {
        for (int i = 0; i < guild.Members.Count; i++)
        {
            GuildMemberRecord m = guild.Members[i];
            if (GuildPermissions.CanManageApplications(m.Rank) &&
                _state.ById.TryGetValue(m.CharacterId, out SocialMember? online))
            {
                output.Add(online.ConnectionId);
            }
        }
    }

    private Guid? FindApplicantId(ulong connectionId, string applicantName)
    {
        lock (_state.Gate)
        {
            return _state.ByConnection.TryGetValue(connectionId, out SocialMember? me) &&
                   _state.GuildOf.TryGetValue(me.CharacterId, out Guild? guild)
                ? this.FindApplicationLocked(guild.Id, applicantName)?.CharacterId
                : null;
        }
    }

    private GuildApplicationRecord? FindApplicationLocked(Guid guildId, string applicantName)
    {
        if (!_state.ApplicationsByGuild.TryGetValue(guildId, out List<GuildApplicationRecord>? list))
        {
            return null;
        }

        for (int i = 0; i < list.Count; i++)
        {
            if (string.Equals(list[i].CharacterName, applicantName, StringComparison.OrdinalIgnoreCase))
            {
                return list[i];
            }
        }

        return null;
    }

    internal static GuildApplicationsView EmptyApplicationsView() => new([], [], [], [], []);
}
