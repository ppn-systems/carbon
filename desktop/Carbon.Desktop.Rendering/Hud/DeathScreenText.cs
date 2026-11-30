// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.Hud;

/// <summary>The lines the death screen draws (ADR-031), localized: the title, killer/cause, spawn &amp; revive buttons, diamond balance, and Enter hint.</summary>
/// <param name="Title">"You died".</param>
/// <param name="Cause">The killer's name or the cause of death.</param>
/// <param name="Button">The free Return to Spawn button label (or "Respawning..." while pending).</param>
/// <param name="Hint">The hint under the panel.</param>
/// <param name="SpawnSubtext">Sub-label under the free spawn button.</param>
/// <param name="ReviveHereButton">The in-place diamond revive button label.</param>
/// <param name="ReviveHereSubtext">Cost label under the diamond revive button ("1 Diamond").</param>
/// <param name="DiamondsLine">Player's current diamond balance line.</param>
internal readonly record struct DeathScreenText(
    string Title,
    string Cause,
    string Button,
    string Hint,
    string SpawnSubtext = "",
    string ReviveHereButton = "",
    string ReviveHereSubtext = "",
    string DiamondsLine = "");
