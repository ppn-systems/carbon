// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Threading.Tasks;
using Carbon.Abstractions.Chat;
using Carbon.Abstractions.World;
using Carbon.Application.Chat.Notices;
using Carbon.Application.Chat.RateLimiting;
using Carbon.Application.Chat.Routing;
using Carbon.Application.World.Core.Text;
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
    private readonly ChatAddressing _addressing;
    private readonly ChatDelivery _delivery;

    internal ChatRouter(
        ChatRules rules,
        ChatRoster roster,
        SystemNotices notices,
        ChatToll toll,
        ChatAddressing addressing,
        ChatDelivery delivery)
    {
        _rules = rules;
        _mask = new ChatProfanityMask(rules.MaskedWords);
        _roster = roster;
        _notices = notices;
        _toll = toll;
        _addressing = addressing;
        _delivery = delivery;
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

        if (!_addressing.TryAddress(sender, channel, targetName, out List<ulong>? group, out ChatMember? target) ||
            !_toll.TryPassRateLimit(sender, channel))
        {
            return;
        }

        string line = _mask.Apply(clean);
        // ADR-058 D11: the fee is charged last, after every check that can refuse the line, and only then is it sent.
        if (channel == ChatChannel.World && !await _toll.TryPayWorldFeeAsync(sender).ConfigureAwait(false))
        {
            return;
        }

        await _delivery.DeliverAsync(sender, channel, clean, line, group, target).ConfigureAwait(false);
    }
}
