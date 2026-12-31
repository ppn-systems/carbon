// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Maps.Travel;
using Carbon.Desktop.Abstractions.Localization;

namespace Carbon.Desktop.Hud.Common.Labels;

/// <summary>What a destination of the waystone list is called, in the list and on the World Map.</summary>
internal static class WaystoneDestinationNames
{
    /// <summary>Gets the name of a destination: the player's words for a waystone that has some.</summary>
    public static string Of(WaystoneDestinationKind kind, string name) => kind switch
    {
        WaystoneDestinationKind.HomeBed => GameText.Get("waystone.home"),
        WaystoneDestinationKind.Skyhaven => GameText.Get("waystone.skyhaven"),
        WaystoneDestinationKind.Waystone => name.Length > 0 ? name : GameText.Get("waystone.unnamed"),
        _ => name,
    };
}
