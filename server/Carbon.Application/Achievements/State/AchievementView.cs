// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Application.Achievements.State;

/// <summary>What is copied out of one character while the book is locked, to be sent after.</summary>
/// <param name="CharacterId">The character.</param>
/// <param name="ConnectionId">Its connection, or 0 when offline.</param>
/// <param name="Name">The character name.</param>
/// <param name="TitleId">The held title, or empty.</param>
/// <param name="Counters">The counts.</param>
/// <param name="Earned">The earned achievements.</param>
/// <param name="Audience">Who is told the title.</param>
internal readonly record struct AchievementView(
    Guid CharacterId,
    ulong ConnectionId,
    string Name,
    string TitleId,
    uint[] Counters,
    string[] Earned,
    ulong[] Audience);
