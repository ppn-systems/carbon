// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Abstractions.Chat;
using Carbon.Contracts.Social.Notices;

namespace Carbon.Host.Tests.ScriptedRun;

/// <summary>
/// Writes every notice and offer into the transcript in the order it is sent among the messages of the services, and
/// keeps the offers so that the script can answer them.
/// </summary>
internal sealed class ScriptNotices(ServiceTranscriptSink sink) : ISystemNoticeService
{
    private readonly Dictionary<ulong, Action<bool>> _offers = [];
    private uint _lastOffer;

    public void Notify(ulong connectionId, SystemNoticeKind kind, params string[] args) => sink.Hold("told", connectionId, kind, args);

    public void Announce(string text) => sink.Hold("announced", text);

    public uint Offer(ulong connectionId, SystemNoticeKind kind, TimeSpan lifetime, Action<bool> onAnswer, params string[] args)
    {
        _offers[connectionId] = onAnswer;
        sink.Hold("offered", connectionId, kind, args);
        return ++_lastOffer;
    }

    public void Answer(ulong connectionId, bool accept)
    {
        if (_offers.Remove(connectionId, out Action<bool>? answer))
        {
            answer(accept);
        }
    }
}
