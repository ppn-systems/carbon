// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.Persistence.Identity;

namespace Carbon.Abstractions.Identity;

/// <summary>
/// Result of creating a character under an authenticated account.
/// </summary>
/// <param name="Succeeded">Whether creation succeeded.</param>
/// <param name="FailureReason">Human-readable rejection code when unsuccessful.</param>
/// <param name="Character">Created record when <paramref name="Succeeded"/> is <see langword="true"/>.</param>
public readonly record struct CharacterCreateOutcome(bool Succeeded, string? FailureReason, CharacterRecord? Character);
