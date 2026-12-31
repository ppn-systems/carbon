// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;
using Carbon.Abstractions.Chat;
using Carbon.Application.Chat.Routing;
using Carbon.Application.Social.State;
using Carbon.Contracts.Social.Chat;

namespace Carbon.Application.Chat.Moderation;

/// <summary>
/// What <c>/report</c> may show: the last lines of each player, kept in memory while they are online and for
/// <see cref="Retention"/> after they leave. <see cref="ChatPresence"/> says who entered and who left, <see cref="ChatRouter"/> what was sent.
/// Runs on network threads and never on the tick.
/// </summary>
public sealed class ChatEvidenceLog : IChatEvidence
{
    /// <summary>How long the lines of a player who left stay in memory.</summary>
    public static readonly TimeSpan Retention = TimeSpan.FromMinutes(10);

    private static readonly TimeSpan s_sweepInterval = TimeSpan.FromMinutes(1);

    private readonly TimeProvider _time;
    private readonly ConcurrentDictionary<ulong, Speaker> _byConnection = new();
    private readonly ConcurrentDictionary<string, Speaker> _byName = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, Departed> _departed = new(StringComparer.OrdinalIgnoreCase);
    private long _nextSweepTicks;

    /// <summary>Initializes a new instance of the <see cref="ChatEvidenceLog"/> class.</summary>
    /// <param name="time">Clock (tests pass a fake).</param>
    public ChatEvidenceLog(TimeProvider? time = null) => _time = time ?? TimeProvider.System;

    /// <summary>Gets or sets how a connection's account is found, for the reports made after the player left.</summary>
    public Func<ulong, Guid>? AccountOfConnection { get; set; }

    /// <summary>Gets the number of players who left and whose lines are still kept.</summary>
    internal int DepartedCount => _departed.Count;

    /// <summary>
    /// Starts keeping the lines of a character. One back within <see cref="Retention"/>, or still held by an older
    /// connection, keeps the earlier ones.
    /// </summary>
    public void Entered(ulong connectionId, Guid characterId, string characterName)
    {
        ArgumentException.ThrowIfNullOrEmpty(characterName);
        this.Sweep(force: true);
        RecentChatLines lines = this.TakeOver(connectionId, characterId, characterName);
        Speaker speaker = new(connectionId, characterId, this.AccountOfConnection?.Invoke(connectionId) ?? Guid.Empty, characterName, lines);
        _byConnection[connectionId] = speaker;
        _byName[characterName] = speaker;
    }

    // Whoever held the lines so far never goes to those who left: the lines live on with the new connection.
    private RecentChatLines TakeOver(ulong connectionId, Guid characterId, string characterName)
    {
        if (_byName.TryGetValue(characterName, out Speaker? holder) && holder.CharacterId == characterId)
        {
            if (holder.ConnectionId != connectionId)
            {
                _ = _byConnection.TryRemove(holder.ConnectionId, out _);
            }

            _ = _departed.TryRemove(characterName, out _);
            return holder.Lines;
        }

        return _departed.TryRemove(characterName, out Departed? gone) && gone.Speaker.CharacterId == characterId
            ? gone.Speaker.Lines
            : new RecentChatLines();
    }

    /// <summary>Starts the retention of a player who left.</summary>
    public void Left(ulong connectionId)
    {
        if (_byConnection.TryRemove(connectionId, out Speaker? speaker))
        {
            _ = _byName.TryRemove(new KeyValuePair<string, Speaker>(speaker.Name, speaker));
            _departed[speaker.Name] = new Departed(speaker, _time.GetUtcNow());
        }

        this.Sweep(force: true);
    }

    /// <summary>Keeps a line as typed. <paramref name="whisperTo"/> is the character a whisper reached, else empty.</summary>
    public void LineSent(ulong connectionId, ChatChannel channel, string text, Guid whisperTo)
    {
        this.Sweep(force: false);
        if (!_byConnection.TryGetValue(connectionId, out Speaker? speaker))
        {
            return;
        }

        ReportedChatLine line = new(_time.GetUtcNow(), channel, text);
        speaker.Lines.Add(in line, whisperTo);
    }

    /// <inheritdoc/>
    public bool TryGetReportSubject(string name, Guid reporterCharacterId, out ReportSubject subject)
    {
        this.Sweep(force: true);
        string cleaned = SocialState.ShortName(name);
        ulong connectionId = 0UL;
        Speaker? speaker = null;
        if (cleaned.Length > 0)
        {
            if (_byName.TryGetValue(cleaned, out speaker))
            {
                connectionId = speaker.ConnectionId;
            }
            else if (_departed.TryGetValue(cleaned, out Departed? gone))
            {
                speaker = gone.Speaker;
            }
        }

        if (speaker is null)
        {
            subject = default;
            return false;
        }

        subject = new ReportSubject(
            connectionId, speaker.CharacterId, speaker.AccountId, speaker.Name, speaker.Lines.CollectFor(reporterCharacterId));

        return true;
    }

    // Lazy: players coming, going, talking and being reported are what drop the old lines.
    private void Sweep(bool force)
    {
        if (_departed.IsEmpty)
        {
            return;
        }

        DateTimeOffset now = _time.GetUtcNow();
        if (!force && now.UtcTicks < Interlocked.Read(ref _nextSweepTicks))
        {
            return;
        }

        _ = Interlocked.Exchange(ref _nextSweepTicks, (now + s_sweepInterval).UtcTicks);
        foreach (KeyValuePair<string, Departed> kvp in _departed)
        {
            if (now - kvp.Value.LeftAtUtc >= Retention)
            {
                _ = _departed.TryRemove(kvp);
            }
        }
    }

    private sealed record Speaker(ulong ConnectionId, Guid CharacterId, Guid AccountId, string Name, RecentChatLines Lines);

    private sealed record Departed(Speaker Speaker, DateTimeOffset LeftAtUtc);
}
