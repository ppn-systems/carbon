// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.Economy.Tower;

/// <summary>The monsters and the boss of five floors; the bands come round again after the last.</summary>
/// <param name="Monsters">Monster ids a wave is drawn from.</param>
/// <param name="Boss">Boss monster id.</param>
public sealed record TowerBand(IReadOnlyList<string> Monsters, string Boss);
