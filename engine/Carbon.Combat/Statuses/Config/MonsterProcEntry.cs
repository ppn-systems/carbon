// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.Combat.Statuses.Config;

/// <summary>One resolved monster proc.</summary>
/// <param name="Monster">Monster id from <c>monsters.json</c>.</param>
/// <param name="Effect">Timed effect applied.</param>
/// <param name="Chance">Chance per landed hit.</param>
/// <param name="Level">Base level before monster level and night scaling (ADR-036 D7).</param>
/// <param name="DurationSeconds">Duration override; 0 uses the effect's duration.</param>
/// <param name="MinDamageFraction">Minimum mitigated damage as a fraction of max HP for the proc to roll (0 = any hit).</param>
public sealed record MonsterProcEntry(
    string Monster,
    StatusEffectDefinition Effect,
    float Chance,
    byte Level = 1,
    float DurationSeconds = 0f,
    float MinDamageFraction = 0f);
