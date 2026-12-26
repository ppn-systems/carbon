// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Hud.Character.Skills;

/// <summary>One line of what a skill does.</summary>
/// <param name="Label">The language key of the word at the left.</param>
/// <param name="Now">The value at the rank held, or at rank 1 before it is learned.</param>
/// <param name="Next">The value the next rank changes it to; empty when it stays, or before the skill is learned.</param>
/// <param name="IsEffect">Whether the line is the side effect.</param>
internal readonly record struct SkillFact(string Label, string Now, string Next, bool IsEffect = false);
