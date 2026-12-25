// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Progression.Modes;

/// <summary>How a player stands to Creative Mode (ADR-078).</summary>
/// <param name="Creative">Whether the player plays in Creative Mode.</param>
/// <param name="Flying">Whether the player flies; only a creative player does.</param>
public readonly record struct CreativeStanding(bool Creative, bool Flying);
