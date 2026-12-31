// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using Carbon.Abstractions.Chat;
using Carbon.Contracts.Social.Chat;

namespace Carbon.Application.Chat.Routing;

/// <summary>
/// The last <see cref="Capacity"/> lines one player sent. Thread-safe: a player who came back shares it with the record
/// of the visit before.
/// </summary>
internal sealed class RecentChatLines
{
    public const int Capacity = 10;

    private readonly (ReportedChatLine Line, Guid WhisperTo)[] _ring = new (ReportedChatLine, Guid)[Capacity];
    private readonly Lock _gate = new();
    private int _next;
    private int _count;

    /// <summary>Keeps a line. <paramref name="whisperTo"/> is the character a whisper reached, else empty.</summary>
    public void Add(in ReportedChatLine line, Guid whisperTo)
    {
        lock (_gate)
        {
            _ring[_next] = (line, whisperTo);
            _next = (_next + 1) % Capacity;
            _count = Math.Min(_count + 1, Capacity);
        }
    }

    /// <summary>Gets the lines <paramref name="reporterCharacterId"/> may show as evidence, oldest first.</summary>
    public List<ReportedChatLine> CollectFor(Guid reporterCharacterId)
    {
        lock (_gate)
        {
            List<ReportedChatLine> lines = new(_count);
            for (int i = 0; i < _count; i++)
            {
                (ReportedChatLine line, Guid whisperTo) = _ring[(_next - _count + i + Capacity) % Capacity];
                if (line.Channel != ChatChannel.Whisper || (whisperTo != Guid.Empty && whisperTo == reporterCharacterId))
                {
                    lines.Add(line);
                }
            }

            return lines;
        }
    }
}
