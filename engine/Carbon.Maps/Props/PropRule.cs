// Copyright (c) 2026 PPN Systems. All rights reserved.


using Carbon.Maps.Data;

namespace Carbon.Maps.Props;

/// <summary>
/// One candidate prop in a rule list. Candidates are tried in order: the first whose
/// <see cref="MaxRoll"/> exceeds the tile's roll and whose <see cref="MinFoliage"/> is met wins.
/// </summary>
/// <param name="Type">Prop type.</param>
/// <param name="MaxRoll">The tile roll (0..1) must be below this.</param>
/// <param name="Radius">Base radius in world units, scaled by the per-tile size variation.</param>
/// <param name="IsSolid">Whether the prop blocks movement.</param>
/// <param name="Primary">Primary RGBA colour.</param>
/// <param name="Secondary">Secondary RGBA colour.</param>
/// <param name="MinFoliage">Minimum foliage density for this candidate.</param>
public readonly record struct PropRule(
    MapPropKind Type,
    float MaxRoll,
    float Radius,
    bool IsSolid,
    uint Primary,
    uint Secondary,
    float MinFoliage = 0f);
