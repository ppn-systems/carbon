// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Configuration.Modding;
using Carbon.Configuration.Modding.Assets;

namespace Carbon.Desktop.Hud.Settings.Mods;

/// <summary>What was found of the packs: the local folder's and the server's.</summary>
/// <param name="Packs">The local packs as discovery lists them: the chosen ones base first, then the others.</param>
/// <param name="LeftOut">What could not be used, and why.</param>
/// <param name="ServerMods">The packs the server announced.</param>
/// <param name="IsConnected">Whether a server is connected, whose packs then count.</param>
public sealed record ModPackScan(
    IReadOnlyList<DiscoveredModEntry> Packs,
    IReadOnlyList<ModLeftOut> LeftOut,
    IReadOnlyList<ServerModSummary> ServerMods,
    bool IsConnected);
