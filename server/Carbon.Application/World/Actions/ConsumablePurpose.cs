// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Application.World.Combat;
using Carbon.Application.World.FastTravel;
using Carbon.Application.World.Players;
using Carbon.Application.World.Progression;
using Carbon.Application.World.Replication;
using Carbon.Contracts.Common;
using Carbon.Items.Definitions;
using Carbon.Progression.Skills;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Actions;

/// <summary>
/// What an ordinary consumable is taken for: a respec elixir (ADR-081), a horn (<see cref="HornUse"/>), a recall, or else the
/// restores and effects of a potion. Called only under the world lock.
/// </summary>
internal sealed class ConsumablePurpose(
    AttributeAllocation attributes,
    PlayerUpdateReplicator updates,
    CombatAnnouncer announcer,
    WorldSimulation simulation,
    HornUse horns,
    JourneyPreparations journeys,
    ConsumableEffects effects)
{
    private readonly AttributeAllocation _attributes = attributes ?? throw new ArgumentNullException(nameof(attributes));
    private readonly PlayerUpdateReplicator _updates = updates ?? throw new ArgumentNullException(nameof(updates));
    private readonly CombatAnnouncer _announcer = announcer ?? throw new ArgumentNullException(nameof(announcer));
    private readonly WorldSimulation _simulation = simulation ?? throw new ArgumentNullException(nameof(simulation));
    private readonly HornUse _horns = horns ?? throw new ArgumentNullException(nameof(horns));
    private readonly JourneyPreparations _journeys = journeys ?? throw new ArgumentNullException(nameof(journeys));
    private readonly ConsumableEffects _effects = effects ?? throw new ArgumentNullException(nameof(effects));

    /// <summary>Does what the item is for; <see cref="ConsumableOutcome.Done"/> means the item is used up.</summary>
    public ConsumableOutcome Take(PlayerState state, ItemArchetype item)
    {
        if (item.ResetsAttributes)
        {
            return this.TryResetAttributes(state) ? ConsumableOutcome.Done : ConsumableOutcome.Refused;
        }

        if (_horns.TryBlow(state, item, out ConsumableOutcome blown))
        {
            return blown;
        }

        if (item.TriggersHomeRecall)
        {
            // ADR-187 D2: the scroll stays in the bag until the journey starts; the preparation tells a refusal itself.
            _journeys.BeginRecallLocked(state);
            return ConsumableOutcome.Refused;
        }

        return _effects.Apply(state, item) ? ConsumableOutcome.Done : ConsumableOutcome.Nothing;
    }

    private bool TryResetAttributes(PlayerState state)
    {
        if (_attributes.TryReset(state, out _) != OpStatus.Ok)
        {
            return false;
        }

        if (_simulation.Entities.HasTransform(state.Entity))
        {
            Vector2 position = _simulation.Entities.GetTransform(state.Entity).Position;
            _updates.StageEquipment(state, position);
            _announcer.QueueSkillCast(position, Vector2.UnitX, state.Session.PlayerNetworkId, (byte)SkillCatalog.VitalSurgeId);
        }

        return true;
    }
}
