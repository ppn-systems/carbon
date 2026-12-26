// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Application.World.Projectiles;

/// <summary>
/// What a shot may inflict on whom it wounds: the effect, its chance and level, and the skill it is put down to. A value
/// without an effect key inflicts nothing.
/// </summary>
internal readonly record struct ShotAffliction(string? EffectKey, float Chance, byte Level, ushort SkillId);
