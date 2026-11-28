// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.Desktop.Menu.Server;

/// <summary>Whether a server answered its reachability check.</summary>
internal enum ServerHealth
{
    Checking,
    Online,
    Unreachable,
}
