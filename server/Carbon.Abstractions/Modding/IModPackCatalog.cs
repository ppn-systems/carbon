// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Configuration.Modding;

namespace Carbon.Abstractions.Modding;

/// <summary>
/// Read-only port exposing active community mod packs loaded by the host configuration store (ADR-069).
/// </summary>
public interface IModPackCatalog
{
    /// <summary>Gets active discovered community mod packs in deterministic load order.</summary>
    IReadOnlyList<ModPackEntry> LoadedMods { get; }
}
