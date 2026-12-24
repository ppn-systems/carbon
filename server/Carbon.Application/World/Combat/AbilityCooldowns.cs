// Copyright (c) 2026 PPN Systems. All rights reserved.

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

    /// <summary>Starts the ability's cooldown from this tick.</summary>
    public void Start(Entity entity, uint abilityId, uint durationTicks) =>
        _simulation.Entities.GetAttachmentStore<CooldownTracker>()
            .GetOrAdd(entity, static () => new CooldownTracker())
            .StartCooldown(abilityId, _clock.CurrentTick, durationTicks);
}
