// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading.Tasks;
using Carbon.Abstractions.Social;
using Carbon.Abstractions.World.Commerce;
using Carbon.Contracts.Social;
using Carbon.Social.Guilds;

namespace Carbon.Application.Social;

/// <summary>Founds a guild (ADR-060): the name, the tag and the price.</summary>
internal sealed class GuildFounding(
    SocialState state,
    GuildRegistry registry,
    GuildBroadcast broadcast,
    GuildNameRules names,
    IGoldFeeCollector? gold,
    Func<long> createCost,
    TimeProvider time)
{
    private readonly SocialState _state = state;
    private readonly GuildRegistry _registry = registry;
    private readonly GuildBroadcast _broadcast = broadcast;
    private readonly GuildNameRules _names = names;
    private readonly IGoldFeeCollector? _gold = gold;
    private readonly Func<long> _createCost = createCost;
    private readonly TimeProvider _time = time;

    public async ValueTask CreateAsync(ulong connectionId, string? guildName, string? guildTag)
    {
        if (!_names.TryCleanName(guildName, out string name) || !_names.TryCleanTag(guildTag, out string tag))
        {
            await _state.RefuseAsync(connectionId, SystemNoticeKind.GuildNameInvalid).ConfigureAwait(false);
            return;
        }

        string nameKey = GuildNameRules.NameKey(name);
        SocialMember me;
        lock (_state.Gate)
        {
            if (!_state.ByConnection.TryGetValue(connectionId, out SocialMember? sender))
            {
                return;
            }

            me = sender;
            if (_registry.IsBoundLocked(me.CharacterId))
            {
                _state.Notices.Notify(connectionId, SystemNoticeKind.AlreadyInGuild, me.Name);
                return;
            }

            // Reserved while the gold is charged on the world tick.
            if (!_registry.TryReserveLocked(nameKey, tag, me.CharacterId))
            {
                _state.Notices.Notify(connectionId, SystemNoticeKind.GuildNameTaken);
                return;
            }
        }

        long cost = Math.Max(0L, _createCost());
        bool paid = cost == 0L || _gold is null || await _gold.TryChargeGoldAsync(connectionId, cost).ConfigureAwait(false);
        Guild guild;
        List<ulong> everyone = [];
        List<(ulong[] Officers, GuildApplicationsView View)> appUpdates = [];
        lock (_state.Gate)
        {
            if (!paid)
            {
                _registry.ReleaseLocked(nameKey, tag, me.CharacterId);
                _state.Notices.Notify(connectionId, SystemNoticeKind.InsufficientGold, cost.ToString(CultureInfo.InvariantCulture));
                return;
            }

            Guid guildId = Guid.NewGuid();
            DateTimeOffset createdUtc = _time.GetUtcNow();
            GuildMember founder = new(me.CharacterId, me.Name, GuildRank.Leader, me.Power, me.ClassId, 0L, _time.GetUtcNow().ToUnixTimeSeconds());
            HashSet<Guid> touchedGuilds = [];
            guild = Guild.Found(guildId, name, tag, createdUtc, founder);
            _registry.FoundLocked(guild, touchedGuilds);
            _broadcast.CollectApplicationUpdatesLocked(touchedGuilds, appUpdates);
            everyone.AddRange(_state.ByConnection.Keys);
        }

        _state.Notices.Notify(connectionId, SystemNoticeKind.GuildCreated, name, tag);
        _broadcast.SendGuildInfo(guild);
        _broadcast.SendTag(everyone, me.Name, tag);
        _broadcast.SendApplicationUpdates(appUpdates);
        await _state.DrainSavesAsync().ConfigureAwait(false);
    }
}
