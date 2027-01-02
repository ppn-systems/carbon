// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.App.Hud.Banners;

/// <summary>The lines the death screen draws (ADR-031), localized.</summary>
/// <param name="Cause">The killer's name or the cause of death.</param>
/// <param name="LootLine">The dropped gold and its countdown; empty when nothing dropped or it is gone.</param>
/// <param name="DiamondsLine">Why the revival costs what it does: the purse, or that it holds too few.</param>
/// <param name="Button">The free Return to Spawn button label (or "Respawning..." while pending).</param>
/// <param name="SpawnSubtext">Sub-label under the free spawn button.</param>
/// <param name="ReviveHereButton">The in-place diamond revive button label.</param>
/// <param name="ReviveHereSubtext">Cost label under the diamond revive button ("1 Diamond").</param>
/// <param name="Title">The line over the cause under the ground; empty elsewhere.</param>
internal readonly record struct DeathScreenText(
    string Cause,
    string LootLine,
    string DiamondsLine,
    string Button,
    string SpawnSubtext,
    string ReviveHereButton,
    string ReviveHereSubtext,
    string Title = "");
