// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using System.Threading.Tasks;
using Carbon.Abstractions.World.Commerce;
using Carbon.Application.Chat.Moderation;
using Carbon.Application.Chat.Notices;
using Carbon.Contracts.Social.Chat;
using Carbon.Contracts.Social.Notices;

namespace Carbon.Application.Chat.RateLimiting;

/// <summary>What a line costs (ADR-058): a place in the channel's rate limit, and on World a diamond fee.</summary>
internal sealed class ChatToll
{
    private readonly ChatRules _rules;
    private readonly ChatModerationBook _moderation;
    private readonly SystemNotices _notices;
    private readonly IDiamondFeeCollector? _fees;
    private readonly TimeProvider _time;

    public ChatToll(ChatRules rules, ChatModerationBook moderation, SystemNotices notices, IDiamondFeeCollector? fees, TimeProvider time)
    {
        _rules = rules;
        _moderation = moderation;
        _notices = notices;
        _fees = fees;
        _time = time;
    }

    /// <summary>Gets the diamonds one World line costs (0 when there is no fee collector).</summary>
    public int WorldFee => _fees is null ? 0 : _rules.WorldFeeDiamonds;

    /// <summary>Counts the line against the sender's limit; a refused sender is told why.</summary>
    public bool TryPassRateLimit(ChatMember sender, ChatChannel channel)
    {
        DateTimeOffset now = _time.GetUtcNow();
        ChatRateDecision decision = sender.Moderation.Check(channel, now, _rules, out bool muteStarted, out TimeSpan left);
        if (muteStarted)
        {
            _ = _moderation.SaveAsync(sender.Moderation);
        }

        if (decision == ChatRateDecision.Allowed)
        {
            return true;
        }

        if (decision == ChatRateDecision.Muted)
        {
            int seconds = (int)Math.Ceiling(Math.Max(1d, left.TotalSeconds));
            _notices.Tell(sender, SystemNoticeKind.Muted, seconds.ToString(CultureInfo.InvariantCulture));
        }
        else
        {
            _notices.Tell(sender, SystemNoticeKind.RateLimited);
        }

        return false;
    }

    /// <summary>Takes the World fee; a sender who cannot pay is told the price.</summary>
    public async ValueTask<bool> TryPayWorldFeeAsync(ChatMember sender)
    {
        int fee = this.WorldFee;
        if (fee > 0 && !await _fees!.TryChargeDiamondsAsync(sender.ConnectionId, fee).ConfigureAwait(false))
        {
            _notices.Tell(sender, SystemNoticeKind.InsufficientDiamonds, fee.ToString(CultureInfo.InvariantCulture));
            return false;
        }

        return true;
    }
}
