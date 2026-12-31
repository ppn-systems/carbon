// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Application.Social.State;

/// <summary>
/// The one answer to "what is this character shown as": the live values while online, else the last known ones the
/// caller holds. Needs the social gate.
/// </summary>
internal sealed class ShownCharacters(SocialState state)
{
    public ShownCharacter ShownLocked(Guid characterId, string name, ulong power, byte classId, long lastOnlineUnixSeconds) =>
        state.ById.TryGetValue(characterId, out SocialMember? online)
            ? new ShownCharacter(online.ConnectionId, online.Name, online.Power, online.ClassId, 0L)
            : new ShownCharacter(0UL, name, power, classId, lastOnlineUnixSeconds);

    public ulong? LivePowerLocked(Guid characterId) => state.ById.TryGetValue(characterId, out SocialMember? online) ? online.Power : null;
}
