// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.World.Snapshots;

namespace Carbon.Application.World.Rift;

/// <summary>A party member a rift was offered to.</summary>
internal sealed class RiftCandidate(Guid characterId, string name)
{
    public Guid CharacterId { get; } = characterId;

    public string Name { get; } = name;

    /// <summary>The member's connection in Skyhaven, or 0.</summary>
    public ulong ConnectionId { get; set; }

    /// <summary>The connection the member agreed on, or 0: a new connection has to agree again.</summary>
    public ulong AgreedOn { get; set; }

    public bool HasDeclined { get; set; }

    public RiftStatusSnapshot LastSent { get; set; }
}
