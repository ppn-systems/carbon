// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Application.World.WorldBoss.Rewards;

/// <summary>
/// A reward not paid yet: the character, its turn, until when an absent one may come back, and what the turn's boss was,
/// so any world can pay it. <paramref name="Told"/>: the player heard that their wallet holds it back.
/// </summary>
internal readonly record struct BossClaim(
    Guid CharacterId, long Turn, long ExpiresUnixSeconds, string Monster, ushort Archetype, int Level, ulong Experience, bool Told = false);
