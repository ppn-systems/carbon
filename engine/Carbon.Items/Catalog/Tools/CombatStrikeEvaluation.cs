// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.Items.Catalog.Tools;

/// <summary>
/// Result of evaluating a melee weapon/tool strike against a combat entity.
/// </summary>
/// <param name="Damage">Effective damage before critical strike multiplier.</param>
/// <param name="DurabilityLoss">Wear deducted from the active tool/weapon on hit.</param>
/// <param name="Outcome">Semantic classification for HUD feedback.</param>
public readonly record struct CombatStrikeEvaluation(
    float Damage,
    float DurabilityLoss,
    ToolStrikeOutcome Outcome);
