// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Combat.War;

/// <summary>What today's wars still allow two guilds that are about to end one.</summary>
/// <param name="FirstScored">Wars that already gave the first guild renown today.</param>
/// <param name="SecondScored">Wars that already gave the second guild renown today.</param>
/// <param name="HaveMet">Whether the two already had a war that counted today.</param>
public readonly record struct GuildWarDayTally(int FirstScored, int SecondScored, bool HaveMet);
