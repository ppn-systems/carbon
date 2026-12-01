// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Abstractions.Social;

/// <summary>One friend as the client shows them (ADR-060): a name and whether they are online. Never a location.</summary>
/// <param name="Name">Character name.</param>
/// <param name="Online">Whether the friend is online.</param>
public readonly record struct FriendEntry(string Name, bool Online);
