// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.World.Hosting;
using Carbon.Combat.Cooldowns;
using Carbon.Simulation.ECS;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Combat;

/// <summary>When each entity may use an ability again. Called only under the world lock.</summary>
internal sealed class AbilityCooldowns
{
    private readonly WorldSimulation _simulation;
    private readonly IWorldClock _clock;

    /// <summary>Initializes a new instance of the <see cref="AbilityCooldowns"/> class.</summary>
    public AbilityCooldowns(WorldSimulation simulation, IWorldClock clock)
    {
        _simulation = simulation;
        _clock = clock;
    }

    /// <summary>Gets whether the ability is ready this tick.</summary>
    public bool IsReady(Entity entity, uint abilityId) =>
        !_simulation.Entities.GetAttachmentStore<CooldownTracker>().TryGet(entity, out CooldownTracker? tracker) ||
        tracker.IsReady(abilityId, _clock.CurrentTick);

    /// <summary>Gets how many ticks the ability still waits.</summary>
    public uint RemainingTicks(Entity entity, uint abilityId) =>
        _simulation.Entities.GetAttachmentStore<CooldownTracker>().TryGet(entity, out CooldownTracker? tracker)
            ? tracker.GetRemainingTicks(abilityId, _clock.CurrentTick)
            : 0U;

    /// <summary>Gets how many cooldowns the entity has room to run, the most <see cref="CopyActive"/> can write.</summary>
    public int Tracked(Entity entity) =>
        _simulation.Entities.GetAttachmentStore<CooldownTracker>().TryGet(entity, out CooldownTracker? tracker)
            ? tracker.EntryCount
            : 0;

    /// <summary>Copies the cooldowns still running on the entity; returns how many.</summary>
    public int CopyActive(Entity entity, Span<(uint AbilityId, uint RemainingTicks)> destination)
    {
        if (!_simulation.Entities.GetAttachmentStore<CooldownTracker>().TryGet(entity, out CooldownTracker? tracker))
        {
            return 0;
        }

        _ = tracker.TryCopyActive(_clock.CurrentTick, destination, out int count);
        return count;
    }

    /// <summary>Remembers the entity's skill and potion cooldowns under the character who leaves it.</summary>
    public void Keep(CooldownLedger ledger, Guid characterId, Entity entity, int tickRate, DateTimeOffset now)
    {
        if (_simulation.Entities.GetAttachmentStore<CooldownTracker>().TryGet(entity, out CooldownTracker? tracker))
        {
            ledger.Keep(characterId, tracker, _clock.CurrentTick, tickRate, now);
        }
    }

    /// <summary>Puts the character's remembered cooldowns back on their new entity.</summary>
    public void Restore(CooldownLedger ledger, Guid characterId, Entity entity, int tickRate, DateTimeOffset now)
    {
        if (ledger.Holds(characterId))
        {
            CooldownTracker tracker = _simulation.Entities.GetAttachmentStore<CooldownTracker>().GetOrAdd(entity, static () => new CooldownTracker());
            ledger.Restore(characterId, tracker, _clock.CurrentTick, tickRate, now);
        }
    }

    /// <summary>Starts the ability's cooldown from this tick.</summary>
    public void Start(Entity entity, uint abilityId, uint durationTicks) =>
        _simulation.Entities.GetAttachmentStore<CooldownTracker>()
            .GetOrAdd(entity, static () => new CooldownTracker())
            .StartCooldown(abilityId, _clock.CurrentTick, durationTicks);
}
