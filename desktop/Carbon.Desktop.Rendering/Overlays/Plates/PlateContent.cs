// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.Overlays.Plates;

/// <summary>What one plate shows.</summary>
/// <param name="Bar">The health bar, if any.</param>
/// <param name="Name">Whether the name is written.</param>
/// <param name="Level">Whether the level stands before the name.</param>
/// <param name="TitleRow">Whether a player's title row stands over the name.</param>
/// <param name="Diamonds">How many rank diamonds mark it.</param>
/// <param name="Face">The face the name is written in.</param>
/// <param name="Goal">Whether the quest's goal sign stands over it.</param>
/// <param name="Forge">Whether the title row says which key opens the forge.</param>
internal readonly record struct PlateContent(
    PlateBar Bar = PlateBar.None,
    bool Name = false,
    bool Level = false,
    bool TitleRow = false,
    int Diamonds = 0,
    PlateFace Face = PlateFace.Ui,
    bool Goal = false,
    bool Forge = false)
{
    /// <summary>Gets whether there is nothing to draw.</summary>
    public bool IsNothing => this.Bar == PlateBar.None && !this.Name && this.Diamonds == 0 && !this.Goal;
}
