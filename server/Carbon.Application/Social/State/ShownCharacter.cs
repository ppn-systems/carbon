// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Application.Social.State;

/// <summary>What others see of a character.</summary>
internal readonly record struct ShownCharacter(
    ulong ConnectionId, string Name, ulong Power, byte ClassId, long LastOnlineUnixSeconds)
{
    public bool Online => this.ConnectionId != 0UL;
}
