// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Abstractions.Persistence.Identity;

/// <summary>
/// The bed a character calls home (ADR-139): the one they slept in last, theirs or a host's. Only the anchor tile of
/// the bed is kept; whether it still counts is asked of the world each time.
/// </summary>
/// <param name="WorldId">The world of the bed; <see langword="null"/> or empty when no bed was ever slept in.</param>
/// <param name="TileX">World tile X of the bed's anchor.</param>
/// <param name="TileY">World tile Y of the bed's anchor.</param>
public readonly record struct CharacterHome(string? WorldId, int TileX, int TileY)
{
    /// <summary>Gets whether a bed was ever made home.</summary>
    public bool IsSet => !string.IsNullOrEmpty(this.WorldId);
}
