// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading.Tasks;
using Carbon.Abstractions.Social.Guilds;
using Carbon.Application.Social.Applications;
using Carbon.Application.Social.Guilds;
using Carbon.Application.Social.State;
using Carbon.Contracts.Social.Guilds;
using Carbon.Contracts.Social.Notices;
using Carbon.Social.Guilds;

namespace Carbon.Application.Social.Membership.Operations;

/// <summary>A player founds a guild: the name is reserved, the fee paid on the world tick, then the guild exists.</summary>
internal sealed class GuildFounding(
    SocialState state,
    GuildRegistry registry,
    GuildMessages messages,
    ApplicationMessages applications,
    GuildNameRules names,
    FoundingFee fee,
    TimeProvider time)
{
    public async ValueTask CreateAsync(ulong connectionId, string guildName, string guildTag)
    {
        if (!names.TryCleanName(guildName, out string name) || !names.TryCleanTag(guildTag, out string tag))
        {
            await state.RefuseAsync(connectionId, SystemNoticeKind.GuildNameInvalid).ConfigureAwait(false);
            return;
        }

        string nameKey = GuildNameRules.NameKey(name);
        SocialMember me;
        lock (state.Gate)
        {
            if (!state.ByConnection.TryGetValue(connectionId, out SocialMember? sender))
            {
                return;
            }

            me = sender;
            if (registry.IsBoundLocked(me.CharacterId))
            {
                state.Notices.Notify(connectionId, SystemNoticeKind.AlreadyInGuild, me.Name);
                return;
            }

            // Reserved while the gold is charged on the world tick.
            if (!registry.TryReserveLocked(nameKey, tag, me.CharacterId))
            {
                state.Notices.Notify(connectionId, SystemNoticeKind.GuildNameTaken);
                return;
            }
        }

        long cost = fee.Cost;
        bool paid = await fee.TryPayAsync(connectionId, cost).ConfigureAwait(false);
        Guild guild;
        List<ulong> everyone = [];
        List<(ulong[] Officers, GuildApplicationsView View)> applicationUpdates = [];
        lock (state.Gate)
        {
            if (!paid)
            {
                registry.ReleaseLocked(nameKey, tag, me.CharacterId);
                state.Notices.Notify(connectionId, SystemNoticeKind.InsufficientGold, cost.ToString(CultureInfo.InvariantCulture));
                return;
            }

            Guid guildId = Guid.NewGuid();
            DateTimeOffset createdUtc = time.GetUtcNow();
            GuildMember founder = new(me.CharacterId, me.Name, GuildRank.Leader, me.Power, me.ClassId, 0L, time.GetUtcNow().ToUnixTimeSeconds());
            HashSet<Guid> touched = [];
            guild = Guild.Found(guildId, name, tag, createdUtc, founder);
            registry.FoundLocked(guild, touched);
            applications.CollectUpdatesLocked(touched, applicationUpdates);
            everyone.AddRange(state.ByConnection.Keys);
        }

        state.Notices.Notify(connectionId, SystemNoticeKind.GuildCreated, name, tag);
        messages.SendGuildChangedEvent(guild);
        messages.SendTag(everyone, me.Name, tag);
        applications.SendUpdates(applicationUpdates);
        await state.DrainSavesAsync().ConfigureAwait(false);
    }
}
