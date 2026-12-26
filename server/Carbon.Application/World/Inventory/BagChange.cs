// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Application.World.Inventory;

/// <summary>What follows a work on a bag beyond its changed slots and the dirty mark.</summary>
/// <param name="Recomputes">The derived stats of the player are computed again.</param>
/// <param name="SendsStats">The player is told their stats.</param>
/// <param name="TellsLevelUp">A level up that waits is told with the stats.</param>
/// <param name="PurseChanged">The player is told their purse.</param>
/// <param name="ShowsLook">Those nearby are told the look, for the changed item is held or worn.</param>
internal readonly record struct BagChange(
    bool Recomputes = false, bool SendsStats = false, bool TellsLevelUp = false, bool PurseChanged = false, bool ShowsLook = false);
