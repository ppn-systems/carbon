// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Adventures.Achievements;

namespace Carbon.Abstractions.Achievements;

/// <summary>Outbound achievement and title packets (ADR-108 D6).</summary>
public interface IAchievementOutboundSink
{
    /// <summary>Sends an <c>AchievementsChangedEvent</c>. The arrays are not changed after the call.</summary>
    void SendAchievementsChangedEvent(ulong connectionId, bool isReply, AchievementResult result, string titleId, uint[] counters, string[] earnedIds);

    /// <summary>Sends a <c>PlayerTitlesChangedEvent</c>.</summary>
    void SendPlayerTitles(ReadOnlySpan<ulong> connectionIds, bool replace, string[] names, string[] titleIds);
}
