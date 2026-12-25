// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading.Tasks;
using Carbon.Abstractions.Social;
using Carbon.Application.Chat;
using Carbon.Contracts.Social;

namespace Carbon.Application.Social;

/// <summary>
/// Handles guild join applications: submit, cancel, accept, decline, and syncing applicant lists to officers (ADR-066).
/// </summary>
internal sealed class GuildApplicationCommands
{
    private readonly SocialState _state;
    private readonly SocialRules _rules;
    private readonly ISocialOutboundSink _sink;
    private readonly GuildRegistry _registry;
    private readonly GuildActorGate _actors;
    private readonly GuildApplicationBook _applications;
    private readonly GuildBroadcast _broadcast;
    private readonly GuildDirectoryQueries _directory;
    private readonly ApplicantLastSeen _lastSeen;
    private readonly TimeProvider _time;

    public GuildApplicationCommands(
        SocialState state,
        SocialRules rules,
        ISocialOutboundSink sink,
        GuildRegistry registry,
        GuildActorGate actors,
        GuildApplicationBook applications,
        GuildBroadcast broadcast,
        GuildDirectoryQueries directory,
        ApplicantLastSeen lastSeen,
        TimeProvider time)
    {
        _state = state;
        _rules = rules;
        _sink = sink;
        _registry = registry;
        _actors = actors;
        _applications = applications;
        _broadcast = broadcast;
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
                if (_registry.TryGetLocked(app.GuildId, out _) && !_registry.TryGetGuildOfLocked(app.CharacterId, out _))
                {
                    _applications.Load(app);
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

            if (_registry.IsBoundLocked(me.CharacterId))
            {
                _state.Notices.Notify(connectionId, SystemNoticeKind.AlreadyInGuild, me.Name);
                return;
            }

            if (!_registry.TryGetByTagLocked(tag, out Guild guild))
            {
                _state.Notices.Notify(connectionId, SystemNoticeKind.NotInGuild);
                return;
            }

            if (guild.Members.Count >= SocialLimits.MaxGuildMembers)
            {
                _state.Notices.Notify(connectionId, SystemNoticeKind.GuildFull);
                return;
            }

            IReadOnlySet<Guid>? myApps = _applications.GuildsAppliedTo(me.CharacterId);
            if (myApps is not null)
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

            if (_applications.Of(guild.Id).Count >= SocialLimits.MaxGuildApplicationsPerGuild)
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
            _applications.File(record);

            guildName = guild.Name;
            applicantName = me.Name;
            _broadcast.CollectOnlineOfficersLocked(guild, officers);
            officerView = _broadcast.BuildApplicationsViewLocked(guild);
            refreshedDirectory = _directory.BuildDirectoryViewLocked(me, me.LastDirectoryQuery, me.LastDirectorySort, me.LastDirectoryPage);
        }

        _state.Notices.Notify(connectionId, SystemNoticeKind.GuildApplicationSent, guildName);
        _sink.SendGuildDirectory(connectionId, refreshedDirectory);
        _broadcast.NotifyAll(officers, SystemNoticeKind.GuildApplicationReceived, applicantName);
        _broadcast.SendToOfficers(officers, officerView);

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

            if (!_registry.TryGetByTagLocked(tag, out Guild guild) || !_applications.Withdraw(guild.Id, me.CharacterId))
            {
                _state.Notices.Notify(connectionId, SystemNoticeKind.GuildApplicationNotFound);
                return;
            }

            guildName = guild.Name;
            _broadcast.CollectOnlineOfficersLocked(guild, officers);
            officerView = _broadcast.BuildApplicationsViewLocked(guild);
            refreshedDirectory = _directory.BuildDirectoryViewLocked(me, me.LastDirectoryQuery, me.LastDirectorySort, me.LastDirectoryPage);
        }

        _state.Notices.Notify(connectionId, SystemNoticeKind.GuildApplicationCancelled, guildName);
        _sink.SendGuildDirectory(connectionId, refreshedDirectory);
        _broadcast.SendToOfficers(officers, officerView);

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
            if (!_actors.TryGetActorLocked(connectionId, static (rank, _) => GuildPermissions.CanManageApplications(rank), out GuildActor actor))
            {
                return;
            }

            Guild guild = actor.Guild;
            GuildApplicationRecord? app = _applications.Find(guild.Id, name);
            if (app is null)
            {
                _state.Notices.Notify(connectionId, SystemNoticeKind.GuildApplicationNotFound);
                return;
            }

            _ = _applications.Withdraw(guild.Id, app.CharacterId);

            guildName = guild.Name;
            if (_state.ById.TryGetValue(app.CharacterId, out SocialMember? onlineDeclined))
            {
                applicantConnection = onlineDeclined.ConnectionId;
            }

            _broadcast.CollectOnlineOfficersLocked(guild, officers);
            officerView = _broadcast.BuildApplicationsViewLocked(guild);
        }

        if (applicantConnection != 0UL)
        {
            _state.Notices.Notify(applicantConnection, SystemNoticeKind.GuildApplicationDeclined, guildName);
        }

        _broadcast.SendToOfficers(officers, officerView);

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
            if (!_actors.TryGetActorLocked(connectionId, static (rank, _) => GuildPermissions.CanManageApplications(rank), out GuildActor actor))
            {
                return;
            }

            guild = actor.Guild;
            GuildApplicationRecord? app = _applications.Find(guild.Id, name);
            if (app is null)
            {
                _state.Notices.Notify(connectionId, SystemNoticeKind.GuildApplicationNotFound);
                return;
            }

            if (_registry.IsBoundLocked(app.CharacterId))
            {
                _ = _applications.Withdraw(guild.Id, app.CharacterId);
                _state.Notices.Notify(connectionId, SystemNoticeKind.AlreadyInGuild, app.CharacterName);
                applicantName = app.CharacterName;
                _broadcast.CollectOnlineOfficersLocked(guild, officers);
                officerView = _broadcast.BuildApplicationsViewLocked(guild);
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

                HashSet<Guid> touchedGuildIds = [];
                long joinedAt = _time.GetUtcNow().ToUnixTimeSeconds();
                GuildMemberRecord recruit = new(app.CharacterId, resolvedName, GuildRank.Member, appPower, appClassId, lastOnline, joinedAt);
                _registry.JoinLocked(guild, recruit, touchedGuildIds);

                joined = true;
                applicantName = resolvedName;
                _broadcast.CollectOnlineMembersLocked(guild, members);
                everyone.AddRange(_state.ByConnection.Keys);
                _broadcast.CollectOnlineOfficersLocked(guild, officers);
                officerView = _broadcast.BuildApplicationsViewLocked(guild);

                // The officers of this guild get its list above; only the other guilds are collected here.
                _ = touchedGuildIds.Remove(guild.Id);
                _broadcast.CollectApplicationUpdatesLocked(touchedGuildIds, extraUpdates);
            }
        }

        if (joined)
        {
            _broadcast.NotifyAll(members, SystemNoticeKind.GuildJoined, applicantName);
            if (applicantConnection != 0UL)
            {
                _state.Notices.Notify(applicantConnection, SystemNoticeKind.GuildApplicationAccepted, guild.Name);
            }

            _broadcast.SendGuildInfo(guild);
            _broadcast.SendTag(everyone, applicantName, guild.Tag);
        }

        _broadcast.SendToOfficers(officers, officerView);

        _broadcast.SendApplicationUpdates(extraUpdates);

        await _state.DrainSavesAsync().ConfigureAwait(false);
    }

    private Guid? FindApplicantId(ulong connectionId, string applicantName)
    {
        lock (_state.Gate)
        {
            return _state.ByConnection.TryGetValue(connectionId, out SocialMember? me) &&
                   _registry.TryGetGuildOfLocked(me.CharacterId, out Guild guild)
                ? _applications.Find(guild.Id, applicantName)?.CharacterId
                : null;
        }
    }
}
