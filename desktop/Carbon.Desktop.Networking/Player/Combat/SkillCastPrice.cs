// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Progression.Skills;

namespace Carbon.Desktop.Networking.Player.Combat;

/// <summary>What a cast costs.</summary>
/// <param name="Spec">The skill at the hero's rank.</param>
/// <param name="Mana">The mana it takes.</param>
/// <param name="Stamina">The stamina it takes.</param>
internal readonly record struct SkillCastPrice(SkillSpec Spec, float Mana, float Stamina);
