// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.World.Snapshots.Entities;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Identity.Characters;

namespace Carbon.Application.World.Replication.Visibility;

/// <summary>The identity half of an <see cref="EntitySpawnSnapshot"/>: what an entity is and wears.</summary>
internal readonly record struct SpawnIdentity(
    EntityKind Kind,
    string Name,
    ushort Archetype,
    ushort HeadId,
    ushort ChestId,
    ushort LegsId,
    ushort FeetId,
    ushort WeaponId,
    ushort Level,
    int LootCount,
    byte WeaponUpgrade,
    LootCurrency LootCurrency = LootCurrency.None,
    ulong LootOwnerNetworkId = 0UL,
    uint LootProtectionMs = 0U,
    CharacterLook Look = default,
    MonsterRank MonsterRank = MonsterRank.Normal,
    byte WeaponEnchantLines = 0,
    ArmorVfxSnapshot ArmorFx = default,
    ulong Power = 0UL)
{
    /// <summary>Gets the identity used for an entity the world knows nothing more about.</summary>
    public static SpawnIdentity Unknown { get; } = new(EntityKind.Player, "Adventurer", 0, 0, 0, 0, 0, 0, 1, 0, 0);
}
