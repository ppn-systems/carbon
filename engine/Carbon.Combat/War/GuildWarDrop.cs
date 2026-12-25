// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Combat.War;

/// <summary>A fighter whose connection dropped in the fight.</summary>
/// <param name="Side">Their side.</param>
/// <param name="DownUntilTick">The tick they would have stood up; 0 when they were standing.</param>
/// <param name="DroppedTick">The tick they dropped.</param>
public readonly record struct GuildWarDrop(int Side, ulong DownUntilTick, ulong DroppedTick);
