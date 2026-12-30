// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Identity.Characters;

namespace Carbon.Abstractions.World.Snapshots.Entities;

/// <summary>
/// Snapshot sent by the authoritative simulation when an entity enters a player's Area of Interest.
/// </summary>
/// <remarks>
/// For ground loot, <c>LootCurrency</c> says whether it is an item stack or a gold/diamond pile, and <c>LootOwnerNetworkId</c> / <c>LootProtectionMs</c> name the only player who may pick it up and for how much longer
/// (both 0 when anyone may). For a player, <c>Look</c> is the character's race, body type and option choices (ADR-042);
/// it is <see langword="default"/> for every other kind. <c>WeaponEnchantLines</c> is the packed <c>EnchantGlow</c> (line count and
/// dominant category) of the held weapon or the dropped item (ADR-052), for its enchant aura. <c>IsHostile</c> says, of a
/// shot, that it is on the other side of the observer told (ADR-169).
/// </remarks>
public readonly record struct EntitySpawnSnapshot(
    ulong NetworkId,
    EntityKind Kind,
    ushort ArchetypeId,
    string Name,
    float PositionX,
    float PositionY,
    float VelocityX,
    float VelocityY,
    float Radius,
    float CurrentHealth,
    float MaxHealth,
    ushort EquippedHeadId = 0,
    ushort EquippedChestId = 0,
    ushort EquippedLegsId = 0,
    ushort EquippedFeetId = 0,
    ushort EquippedWeaponId = 0,
    ushort Level = 1,
    int LootCount = 0,
    byte WeaponUpgradeLevel = 0,
    LootCurrency LootCurrency = LootCurrency.None,
    ulong LootOwnerNetworkId = 0UL,
    uint LootProtectionMs = 0U,
    CharacterLook Look = default,
    MonsterRank MonsterRank = MonsterRank.Normal,
    byte WeaponEnchantLines = 0,
    ArmorVfxSnapshot ArmorFx = default,
    ushort VisualEffects = 0,
    ulong Power = 0UL,
    bool IsHostile = false);
