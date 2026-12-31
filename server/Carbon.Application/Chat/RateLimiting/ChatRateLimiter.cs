// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Social.Chat;

namespace Carbon.Application.Chat.RateLimiting;

/// <summary>
/// One player's chat rate limit (ADR-058): a token bucket shared by every channel plus a stricter one for World, and
/// mute escalation. A line over a bucket's limit is dropped and counts as a violation; <see cref="ChatRules.ViolationsBeforeMute"/>
/// violations inside <see cref="ChatRules.ViolationWindowSeconds"/> mute the player for the next step of
/// <see cref="ChatRules.MuteStepsSeconds"/>. The escalation starts over once a mute has been over for
/// <see cref="ChatRules.MuteResetSeconds"/>. Not thread-safe: the caller locks.
/// </summary>
public sealed class ChatRateLimiter
{
    private double _allTokens = double.NaN;
    private double _worldTokens = double.NaN;
    private DateTimeOffset _lastRefill;
    private int _violations;
    private DateTimeOffset _firstViolation;

    /// <summary>Gets the end of the current (or last) mute; <see cref="DateTimeOffset.MinValue"/> when never muted.</summary>
    public DateTimeOffset MutedUntil { get; private set; } = DateTimeOffset.MinValue;

    /// <summary>Gets the escalation step of the last mute (0 = never muted).</summary>
    public byte MuteLevel { get; private set; }

    /// <summary>Restores a saved mute.</summary>
    /// <param name="mutedUntil">End of the saved mute.</param>
    /// <param name="muteLevel">Saved escalation step.</param>
    public void Restore(DateTimeOffset mutedUntil, byte muteLevel)
    {
        this.MutedUntil = mutedUntil;
        this.MuteLevel = muteLevel;
    }

    /// <summary>Gets whether the player is muted at <paramref name="now"/>.</summary>
    /// <param name="now">Current time.</param>
    /// <returns><see langword="true"/> while muted.</returns>
    public bool IsMuted(DateTimeOffset now) => now < this.MutedUntil;

    /// <summary>Decides whether a line on <paramref name="channel"/> may go out at <paramref name="now"/>, spending tokens when it does.</summary>
    /// <param name="channel">The line's channel.</param>
    /// <param name="now">Current time.</param>
    /// <param name="rules">Chat rules.</param>
    /// <param name="muteStarted">Set when this line started a new mute (the caller saves it).</param>
    /// <returns>The decision.</returns>
    public ChatRateDecision Check(ChatChannel channel, DateTimeOffset now, ChatRules rules, out bool muteStarted)
    {
        ArgumentNullException.ThrowIfNull(rules);
        muteStarted = false;
        if (this.IsMuted(now))
        {
            return ChatRateDecision.Muted;
        }

        this.Refill(now, rules);
        bool isWorld = channel == ChatChannel.World;
        if (_allTokens >= 1d && (!isWorld || _worldTokens >= 1d))
        {
            _allTokens -= 1d;
            if (isWorld)
            {
                _worldTokens -= 1d;
            }

            return ChatRateDecision.Allowed;
        }

        if (_violations == 0 || (now - _firstViolation).TotalSeconds > rules.ViolationWindowSeconds)
        {
            _violations = 0;
            _firstViolation = now;
        }

        _violations++;
        if (_violations < rules.ViolationsBeforeMute)
        {
            return ChatRateDecision.RateLimited;
        }

        // Escalate: a mute that ended long enough ago no longer counts.
        if (this.MuteLevel > 0 && (now - this.MutedUntil).TotalSeconds > rules.MuteResetSeconds)
        {
            this.MuteLevel = 0;
        }

        int step = Math.Min(this.MuteLevel, rules.MuteStepsSeconds.Count - 1);
        this.MuteLevel = (byte)Math.Min(byte.MaxValue, this.MuteLevel + 1);
        this.MutedUntil = now + TimeSpan.FromSeconds(rules.MuteStepsSeconds[step]);
        _violations = 0;
        muteStarted = true;
        return ChatRateDecision.Muted;
    }

    private void Refill(DateTimeOffset now, ChatRules rules)
    {
        if (double.IsNaN(_allTokens))
        {
            _allTokens = rules.AllChannels.Messages;
            _worldTokens = rules.World.Messages;
            _lastRefill = now;
            return;
        }

        double elapsed = Math.Max(0d, (now - _lastRefill).TotalSeconds);
        _lastRefill = now;
        _allTokens = Math.Min(rules.AllChannels.Messages, _allTokens + (elapsed * rules.AllChannels.Messages / rules.AllChannels.Seconds));
        _worldTokens = Math.Min(rules.World.Messages, _worldTokens + (elapsed * rules.World.Messages / rules.World.Seconds));
    }
}
