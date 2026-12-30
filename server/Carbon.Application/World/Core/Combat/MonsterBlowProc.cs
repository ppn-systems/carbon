// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.Application.World.Core.Combat;

/// <summary>A status effect a blow may leave: none when <paramref name="EffectKey"/> is <see langword="null"/>.</summary>
internal readonly record struct MonsterBlowProc(string? EffectKey, float Chance, byte Level);
