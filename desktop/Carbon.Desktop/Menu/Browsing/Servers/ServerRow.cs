// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Configuration.Servers;
using Carbon.Desktop.Abstractions.Discovery;

namespace Carbon.Desktop.Menu.Browsing.Servers;

/// <summary>One row of the server list: a listed server, a world heard nearby, or a line of that group.</summary>
/// <param name="Kind">What the row is.</param>
/// <param name="Server">What a sign-in would join; <see langword="null"/> on a line that cannot be chosen.</param>
/// <param name="World">The world heard, on a row of one.</param>
internal readonly record struct ServerRow(ServerRowKind Kind, GameServer? Server = null, LanWorld? World = null)
{
    /// <summary>Gets whether the focus may stop on the row.</summary>
    public bool CanChoose => this.Server is not null;

    /// <summary>Gets whether the row's world speaks another version, so it cannot be entered.</summary>
    public bool IsOtherVersion => this.World is { CanBeEntered: false };
}
