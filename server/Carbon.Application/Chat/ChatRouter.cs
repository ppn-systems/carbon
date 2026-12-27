// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Carbon.Abstractions.Chat;
using Carbon.Abstractions.Social;
using Carbon.Abstractions.World;
using Carbon.Application.Social;
using Carbon.Contracts.Social.Chat;
using Carbon.Contracts.Social.Notices;

namespace Carbon.Application.Chat;

/// <summary>
/// Routes one chat line (ADR-058): World to every player online, Whisper to one player by name, Nearby to the players the
/// world tick finds within <see cref="ChatRules.NearbyRadius"/> (<see cref="INearbyPlayerQuery"/>), Guild to the sender's
/// online guild members (ADR-060) and Party to the party (ADR-101). Runs on network threads and never takes the world lock.
/// </summary>
public sealed class ChatRouter : IChatService
{
    private readonly ChatRules _rules;
    private readonly ChatProfanityMask _mask;
    private readonly ChatRoster _roster;
    private readonly SystemNotices _notices;
    private readonly ChatToll _toll;
    private readonly ChatAudience _audience;
    private readonly INearbyPlayerQuery _nearby;
    private readonly Func<ulong> _currentTick;
    private readonly IGuildChannel? _guild;
    private readonly IPartyChannel? _party;
    private readonly ChatEvidenceLog? _evidence;

    internal ChatRouter(
        ChatRules rules,
        ChatRoster roster,
        SystemNotices notices,
        ChatToll toll,
        ChatAudience audience,
        INearbyPlayerQuery nearby,
        Func<ulong> currentTick,
        ChatEvidenceLog? evidence,
        IGuildChannel? guild,
        IPartyChannel? party)
    {
        _rules = rules;
        _mask = new ChatProfanityMask(rules.MaskedWords);
        _roster = roster;
        _notices = notices;
        _toll = toll;
        _audience = audience;
        _nearby = nearby ?? throw new ArgumentNullException(nameof(nearby));
        _currentTick = currentTick;
        _evidence = evidence;
        _guild = guild;
        _party = party;
    }

    /// <inheritdoc/>
    public async ValueTask SubmitAsync(ulong connectionId, ChatChannel channel, string? targetName, string? text)
    {
        if (!_roster.TryGet(connectionId, out ChatMember? sender))
        {
            return;
        }

        if (channel is not (ChatChannel.World or ChatChannel.Nearby or ChatChannel.Whisper or ChatChannel.Guild or ChatChannel.Party) ||
            !ChatTextSanitizer.TryClean(text, _rules.MaxTextLength, out string clean))
        {
            _notices.Tell(sender, SystemNoticeKind.MessageRejected);
            return;
        }

        if (!this.TryAddress(sender, channel, targetName, out List<ulong>? group, out ChatMember? target) ||
            !_toll.TryPassRateLimit(sender, channel))
        {
            return;
        }

        string line = _mask.Apply(clean);
        ulong tick = _currentTick();
        if (channel == ChatChannel.World)
        {
            // ADR-058 D11: the fee is charged last, after every check that can refuse the line, and only then is it sent.
            if (!await _toll.TryPayWorldFeeAsync(sender).ConfigureAwait(false))
            {
                return;
            }

            _evidence?.LineSent(sender.ConnectionId, channel, clean, Guid.Empty);
            _audience.SendToAll(sender, line, tick);
        }
        else if (channel == ChatChannel.Whisper)
        {
            bool delivered = !target!.IsBlocking(sender.Name);
            _evidence?.LineSent(sender.ConnectionId, channel, clean, delivered ? target.CharacterId : Guid.Empty);
            _audience.SendWhisper(sender, target, delivered, line, tick);
        }
        else if (channel is ChatChannel.Guild or ChatChannel.Party)
        {
            _evidence?.LineSent(sender.ConnectionId, channel, clean, Guid.Empty);
            _audience.SendToListed(channel, sender, group!, line, tick);
        }
        else
        {
            List<ulong> nearby = new(16);
            if (!await _nearby.CollectNearbyPlayersAsync(sender.ConnectionId, _rules.NearbyRadius, nearby).ConfigureAwait(false))
            {
                return;
            }

            _evidence?.LineSent(sender.ConnectionId, channel, clean, Guid.Empty);
            _audience.SendToListed(channel, sender, nearby, line, tick);
        }
    }

    /// <summary>Finds whom the channel is for; a sender whose channel has nobody to reach is told why.</summary>
    private bool TryAddress(ChatMember sender, ChatChannel channel, string? targetName, out List<ulong>? group, out ChatMember? target)
    {
        group = null;
        target = null;
        if (channel == ChatChannel.Guild)
        {
            // ADR-060: the Guild channel reaches the sender's online guild members; a player in no guild is told so.
            group = new List<ulong>(16);
            if (_guild?.TryCollectGuildRecipients(sender.ConnectionId, group) != true)
            {
                _notices.Tell(sender, SystemNoticeKind.GuildUnavailable);
                return false;
            }
        }

        if (channel == ChatChannel.Party)
        {
            group = new List<ulong>(8);
            if (_party?.TryCollectPartyRecipients(sender.ConnectionId, group) != true)
            {
                _notices.Tell(sender, SystemNoticeKind.PartyRefused, string.Empty);
                return false;
            }
        }

        if (channel == ChatChannel.Whisper)
        {
            if (!ChatTextSanitizer.TryCleanName(targetName, ChatLimits.MaxNameLength, out string name) ||
                !_roster.TryGetByName(name, out target))
            {
                _notices.Tell(sender, SystemNoticeKind.PlayerNotFound, SocialState.ShortName(targetName));
                return false;
            }

            if (target == sender)
            {
                _notices.Tell(sender, SystemNoticeKind.MessageRejected);
                return false;
            }
        }

        return true;
    }
}
