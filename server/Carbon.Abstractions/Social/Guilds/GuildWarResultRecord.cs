// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Abstractions.Social.Guilds;

/// <summary>A war that was fought to its end (ADR-097 D9), kept for the daily limits.</summary>
/// <param name="WarId">Unique id.</param>
/// <param name="FirstGuildId">Challenging guild.</param>
/// <param name="SecondGuildId">Challenged guild.</param>
/// <param name="EndedUnixMs">When it ended.</param>
/// <param name="FirstScore">The challenger's score.</param>
/// <param name="SecondScore">The challenged guild's score.</param>
/// <param name="FirstRenown">Renown the challenger earned (0 when the war did not count for it).</param>
/// <param name="SecondRenown">Renown the challenged guild earned.</param>
public readonly record struct GuildWarResultRecord(
    Guid WarId,
    Guid FirstGuildId,
    Guid SecondGuildId,
    long EndedUnixMs,
    int FirstScore,
    int SecondScore,
    int FirstRenown,
    int SecondRenown);
