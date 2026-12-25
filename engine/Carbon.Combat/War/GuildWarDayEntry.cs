// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Combat.War;

/// <summary>A war that was fought to its end, as the daily limits see it.</summary>
public readonly record struct GuildWarDayEntry(Guid FirstGuildId, Guid SecondGuildId, long EndedUnixMs, int FirstRenown, int SecondRenown);
