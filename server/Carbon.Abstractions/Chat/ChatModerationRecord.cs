// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;

namespace Carbon.Abstractions.Chat;

/// <summary>A character's saved chat moderation state (ADR-058).</summary>
/// <param name="CharacterId">Character id.</param>
/// <param name="BlockedNames">Character names this character blocked (lower case).</param>
/// <param name="MutedUntilUtc">End of the current mute; <see cref="DateTimeOffset.MinValue"/> when not muted.</param>
/// <param name="MuteLevel">Escalation step reached (0 = never muted); the next mute uses the step after it.</param>
public sealed record ChatModerationRecord(
    Guid CharacterId,
    IReadOnlyList<string> BlockedNames,
    DateTimeOffset MutedUntilUtc,
    byte MuteLevel);
