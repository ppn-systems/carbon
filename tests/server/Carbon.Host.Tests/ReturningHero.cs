// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.Persistence.Identity;
using Carbon.Application.World;

namespace Carbon.Host.Tests;

/// <summary>
/// The record a hero comes back to a lone world with: the one that waits to be saved there, as the host's directory
/// picks it, or else the one the test holds.
/// </summary>
internal static class ReturningHero
{
    public static CharacterRecord Newest(this AuthoritativeWorld world, CharacterRecord known) =>
        world.TryGetPendingCharacterSnapshot(known.Id, out CharacterRecord? waiting) && waiting is not null ? waiting : known;
}
