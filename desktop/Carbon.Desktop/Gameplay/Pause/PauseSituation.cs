// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Gameplay.Pause;

/// <summary>What of a frame decides whether a local world should stand.</summary>
/// <param name="OwnWorld">The world is the player's own, and a person plays it.</param>
/// <param name="MenuOpen">The pause menu is on the screen.</param>
/// <param name="Away">The window is left or minimised.</param>
/// <param name="PauseWhenAway">The player wants a left window to pause.</param>
internal readonly record struct PauseSituation(bool OwnWorld, bool MenuOpen, bool Away, bool PauseWhenAway)
{
    /// <summary>Gets whether the world should stand (ADR-199 D3).</summary>
    public bool WantsPause => this.OwnWorld && (this.MenuOpen || (this.Away && this.PauseWhenAway));
}
