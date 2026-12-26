// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Hud.Character.Skills;

/// <summary>What the player's settings let a moment of a skill window do.</summary>
/// <param name="ReduceMotion">Nothing swells or grows.</param>
/// <param name="ReduceFlashes">Flares are faint.</param>
/// <param name="Rings">Rings are drawn; not on the Low preset.</param>
internal readonly record struct SkillMomentStyle(bool ReduceMotion, bool ReduceFlashes, bool Rings);
