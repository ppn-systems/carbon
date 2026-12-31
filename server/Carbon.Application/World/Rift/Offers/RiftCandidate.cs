// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Application.World.Rift.Offers;

/// <summary>A party member a rift was offered to, as the offer knows them now.</summary>
/// <param name="CharacterId">The character.</param>
/// <param name="Name">Their name.</param>
/// <param name="ConnectionId">The connection they are in Skyhaven on, or 0.</param>
/// <param name="AgreedOn">The connection they agreed on, or 0: a new connection has to agree again.</param>
/// <param name="HasDeclined">Whether they said no and have not agreed since.</param>
internal readonly record struct RiftCandidate(Guid CharacterId, string Name, ulong ConnectionId, ulong AgreedOn = 0UL, bool HasDeclined = false)
{
    public bool HasAgreed => this.AgreedOn != 0UL;
}
