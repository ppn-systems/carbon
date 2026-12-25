// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.Configuration.Servers;
using Carbon.Desktop.Abstractions.Localization;

namespace Carbon.Desktop.Menu.Joining;

/// <summary>The name the player sees for a server, in the player's language.</summary>
internal static class ServerNameWording
{
    public static string Of(GameServer server)
    {
        ArgumentNullException.ThrowIfNull(server);
        return server.IsCustom ? GameText.Get("login.server.custom") : server.Name;
    }
}
