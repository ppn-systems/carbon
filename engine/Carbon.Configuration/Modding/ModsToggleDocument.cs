// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.Configuration.Modding;

/// <summary>Optional <c>mods/mods.json</c> disable-list allowing server admins or players to toggle installed mods without deleting them.</summary>
public sealed class ModsToggleDocument
{
    /// <summary>IDs of mods in <c>mods/</c> that should remain disabled.</summary>
    public List<string> DisabledMods { get; set; } = [];
}
