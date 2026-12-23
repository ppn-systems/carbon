// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;

namespace Carbon.Application.Achievements;

/// <summary>What a character already had before its first achievement record (ADR-108 D2).</summary>
public interface IAchievementHistory
{
    /// <summary>Reads the stored counts, indexed by <c>AchievementCounter</c>.</summary>
    Task<uint[]> ReadAsync(Guid characterId);
}
