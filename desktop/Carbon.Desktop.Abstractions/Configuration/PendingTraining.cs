// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Abstractions.Configuration;

/// <summary>A skill being trained and the rank it is to reach.</summary>
public readonly record struct PendingTraining(ushort SkillId, byte Rank);
