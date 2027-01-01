// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.App.Ui.Menu.Server;

/// <summary>Whether a server answered its reachability check.</summary>
internal enum ServerHealth
{
    Checking,
    Online,
    Unreachable,
}
