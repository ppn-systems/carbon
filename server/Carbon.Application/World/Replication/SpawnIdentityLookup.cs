// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Application.World.Actors;
using Carbon.Application.World.Loot;
using Carbon.Application.World.Players;
using Carbon.Application.World.Projectiles;
using Carbon.Contracts.Entities;
using Carbon.Items.Catalog;

namespace Carbon.Application.World.Replication;

/// <summary>Tells the replicator what a network entity is when it spawns for a viewer. Called only under the world lock.</summary>
internal sealed class SpawnIdentityLookup
{
    private readonly PlayerRegistry _players;
    private readonly Dictionary<ulong, NpcActorProfile> _actorsByNetworkId;
    private readonly GroundLootService _groundLoot;
    private readonly ProjectileService _projectiles;
    private readonly Func<ItemRules> _itemRules;
    private readonly ushort _tickRate;
    private readonly PetResolver? _pets;

    /// <summary>Tells what a pet's network id is (ADR-104).</summary>
    public delegate bool PetResolver(ulong networkId, out SpawnIdentity identity);

    /// <summary>Initializes a new instance of the <see cref="SpawnIdentityLookup"/> class.</summary>
    /// <param name="players">Players in the world.</param>
    /// <param name="actorsByNetworkId">Monsters and NPCs by network id.</param>
    /// <param name="groundLoot">Loot stacks on the ground.</param>
    /// <param name="projectiles">Projectiles in flight.</param>
    /// <param name="itemRules">Returns the current item rules (enchantment glow of held gear).</param>
    /// <param name="tickRate">Fixed simulation tick rate (loot protection time).</param>
    /// <param name="pets">Names the pets (ADR-104).</param>
    public SpawnIdentityLookup(
        PlayerRegistry players,
        Dictionary<ulong, NpcActorProfile> actorsByNetworkId,
        GroundLootService groundLoot,
        ProjectileService projectiles,
        Func<ItemRules> itemRules,
        ushort tickRate,
        PetResolver? pets = null)
    {
        _players = players ?? throw new ArgumentNullException(nameof(players));
        _actorsByNetworkId = actorsByNetworkId ?? throw new ArgumentNullException(nameof(actorsByNetworkId));
        _groundLoot = groundLoot ?? throw new ArgumentNullException(nameof(groundLoot));
        _projectiles = projectiles ?? throw new ArgumentNullException(nameof(projectiles));
        _itemRules = itemRules ?? throw new ArgumentNullException(nameof(itemRules));
        _tickRate = tickRate;
        _pets = pets;
    }

    /// <summary>Resolves what a replicated entity is: a player (name, look, gear), an NPC, a loot stack or a projectile.</summary>
    public SpawnIdentity Resolve(ulong networkId)
    {
        if (_players.TryGetByNetworkId(networkId, out PlayerState? state))
        {
            EquipmentLook look = EquipmentLook.Of(state, _itemRules().Enchantments);
            return new SpawnIdentity(
                EntityKind.Player,
                state.Session.CharacterName,
                0,
                look.HeadId,
                look.ChestId,
                look.LegsId,
                look.FeetId,
                look.WeaponId,
                1,
                0,
                look.WeaponUpgrade,
                Look: state.SourceCharacter.Look,
                WeaponEnchantLines: look.WeaponEnchantLines,
                ArmorFx: look.ArmorFx,
                Power: look.Power);
        }

        if (_actorsByNetworkId.TryGetValue(networkId, out NpcActorProfile meta))
        {
            return SpawnIdentity.Unknown with
            {
                Kind = meta.Kind,
                Name = meta.Name,
                Archetype = meta.ArchetypeId,
                HeadId = meta.HeadId,
                ChestId = meta.ChestId,
                LegsId = meta.LegsId,
                FeetId = meta.FeetId,
                WeaponId = meta.WeaponId,
                Level = meta.Level,
                WeaponUpgrade = meta.WeaponUpgrade,
                MonsterRank = meta.Rank,
            };
        }

        if (_pets is not null && _pets(networkId, out SpawnIdentity petIdentity))
        {
            return petIdentity;
        }

        if (_groundLoot.TryGetSpawnIdentity(networkId, _tickRate, out SpawnIdentity lootIdentity))
        {
            return lootIdentity;
        }

        return _projectiles.TryGet(networkId, out ProjectileState projMeta)
            ? SpawnIdentity.Unknown with { Kind = EntityKind.Projectile, Name = string.Empty, Archetype = projMeta.VisualArchetype }
            : SpawnIdentity.Unknown;
    }
}
