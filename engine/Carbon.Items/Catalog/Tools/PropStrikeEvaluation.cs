// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.Items.Catalog.Tools;

/// <summary>
/// Result of evaluating a harvest strike against a flora or mineral world prop.
/// </summary>
/// <param name="Damage">Effective damage dealt to prop durability when tier permits.</param>
/// <param name="EffectiveTier">Effective harvest tier passed into world prop damage check.</param>
/// <param name="DurabilityLoss">Wear deducted from the striking tool or weapon.</param>
/// <param name="Outcome">Semantic suitability classification for UI warnings and sparks.</param>
public readonly record struct PropStrikeEvaluation(
    float Damage,
    byte EffectiveTier,
    float DurabilityLoss,
    ToolStrikeOutcome Outcome);
