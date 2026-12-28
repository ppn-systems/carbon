// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Gameplay.Pause;

/// <summary>What of a frame decides whether a local world should stand.</summary>
/// <param name="OwnWorld">The world is the player's own, and a person plays it.</param>
/// <param name="MenuOpen">The pause menu is on the screen.</param>
/// <param name="Away">The window is left or minimised.</param>
/// <param name="PauseWhenAway">The player wants a left window to pause.</param>
/// <param name="OthersMayCome">The world is open to the local network, or is about to be, or has not closed yet.</param>
internal readonly record struct PauseSituation(bool OwnWorld, bool MenuOpen, bool Away, bool PauseWhenAway, bool OthersMayCome = false)
{
    /// <summary>Gets whether the world should stand (ADR-199 D3): never while others may come (ADR-203 D8).</summary>
    public bool WantsPause => this.OwnWorld && !this.OthersMayCome && (this.MenuOpen || (this.Away && this.PauseWhenAway));
}
