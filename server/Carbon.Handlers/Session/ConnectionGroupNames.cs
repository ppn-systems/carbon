// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Handlers.Session;

/// <summary>
/// Standard Nalix connection group names managed by server handlers and broadcasters.
/// </summary>
public static class ConnectionGroupNames
{
    /// <summary>Group containing every signed-in stream connection eligible for manifest broadcasts.</summary>
    public const string Authenticated = "authenticated";
}
