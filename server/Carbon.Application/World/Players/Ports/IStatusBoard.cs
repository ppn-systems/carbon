// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Combat.Statuses;
using Carbon.Combat.Statuses.Config;
using Carbon.Simulation.ECS;
using Carbon.Survival.Config;

namespace Carbon.Application.World.Players.Ports;

/// <summary>The status effects on the bodies of the world, as a player's life changes them.</summary>
internal interface IStatusBoard
{
    /// <summary>Puts the effect with the key on the target.</summary>
    bool Apply(Entity target, string key, StatusSource source, ushort sourceId = 0, float durationSeconds = 0f, byte level = 1);

    /// <summary>Gets the effects the world knows.</summary>
    StatusEffectCatalog Catalog { get; }

    /// <summary>Takes every effect off the entity.</summary>
    void Clear(Entity entity);

    /// <summary>Mirrors a poison on the entity into their needs.</summary>
    void MirrorPoisonIntoNeeds(Entity entity);

    /// <summary>Takes the effect with the key off the entity.</summary>
    bool RemoveByKey(Entity entity, string effectKey);

    /// <summary>Puts the saved effects back on the entity.</summary>
    void Restore(Entity entity, string persisted, NeedsConfig needsConfig, bool persistedOnly = true);

    /// <summary>Gets the effects on the entity.</summary>
    bool TryGetBuffer(Entity entity, out StatusEffectBuffer buffer);
}
