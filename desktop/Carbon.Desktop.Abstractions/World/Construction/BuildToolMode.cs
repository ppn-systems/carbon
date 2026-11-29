// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Abstractions.World.Construction;

/// <summary>
/// Active tool selected in the Architect Build Palette (ADR-046).
/// </summary>
public enum BuildToolMode : byte
{
    /// <summary>Normal gameplay / held hotbar item mode.</summary>
    None = 0,

    /// <summary>Place blueprints of <see cref="BuildPaletteState.SelectedStructure"/>.</summary>
    Place = 1,

    /// <summary>Cancel blueprints or deconstruct owned structures.</summary>
    Demolish = 2,

    /// <summary>Repair damaged owned structures.</summary>
    Repair = 3,

    /// <summary>Uninstall minifiable furniture / workstations back into kit items.</summary>
    Uninstall = 4,

    /// <summary>Mark or clear No-Roof courtyard zones.</summary>
    NoRoof = 5,
}
