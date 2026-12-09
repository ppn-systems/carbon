// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.Items.Catalog.Tools;

/// <summary>
/// Semantic outcome of swinging an active hotbar item against combat or harvest targets.
/// </summary>
public enum ToolStrikeOutcome : byte
{
    /// <summary>Tool or weapon matches the target cleanly.</summary>
    Optimal = 0,

    /// <summary>Using a combat sword to chop wood deals reduced damage and rapidly dulls the edge.</summary>
    SwordMisuseOnWood = 1,

    /// <summary>Striking hard rock with a sword or wood axe deflects cleanly and chips the blade.</summary>
    BladeBluntOnStone = 2,

    // 3 was WornOutTool: retired by ADR-035 (an item at 0 durability is destroyed, so none is ever "worn out").

    /// <summary>Matching tool type lacks the harvest tier required by this resource node.</summary>
    InsufficientTier = 4,
}
