// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.Configuration.Modding;

/// <summary>
/// Port providing active community mod packs in deterministic dependency load order (ADR-069).
/// </summary>
public interface IModPackSource
{
    /// <summary>Discovers and returns active mod packs in load order.</summary>
    IReadOnlyList<ModPackEntry> Discover();
}
