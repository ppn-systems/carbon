// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Application.World.Combat;
using Carbon.Application.World.Defence;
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
/// What an ordinary consumable is taken for: a respec elixir (ADR-081), a war horn (ADR-096), a recall, or else the
/// restores and effects of a potion. Called only under the world lock.
/// </summary>
internal sealed class ConsumablePurpose(
    CharacterProgressionService progression,
    PlayerUpdateReplicator updates,
    CombatService combat,
    WorldSimulation simulation,
    WarHorn warHorn,
    JourneyPreparations journeys,
    ConsumableEffects effects)
{
    private readonly CharacterProgressionService _progression = progression ?? throw new ArgumentNullException(nameof(progression));
    private readonly PlayerUpdateReplicator _updates = updates ?? throw new ArgumentNullException(nameof(updates));
    private readonly CombatService _combat = combat ?? throw new ArgumentNullException(nameof(combat));
    private readonly WorldSimulation _simulation = simulation ?? throw new ArgumentNullException(nameof(simulation));
    private readonly WarHorn _warHorn = warHorn ?? throw new ArgumentNullException(nameof(warHorn));
    private readonly JourneyPreparations _journeys = journeys ?? throw new ArgumentNullException(nameof(journeys));
    private readonly ConsumableEffects _effects = effects ?? throw new ArgumentNullException(nameof(effects));

    /// <summary>Does what the item is for; <see cref="ConsumableOutcome.Done"/> means the item is used up.</summary>
    public ConsumableOutcome Take(PlayerState state, ItemArchetype item)
    {
        if (item.ResetsAttributes)
        {
            return this.TryResetAttributes(state) ? ConsumableOutcome.Done : ConsumableOutcome.Refused;
        }

        if (item.StartsDefence)
        {
            return _warHorn.TryBlowLocked(state) ? ConsumableOutcome.Done : ConsumableOutcome.Refused;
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
        if (_progression.TryResetAttributes(state, out _) != OpStatus.Ok)
        {
            return false;
        }

        if (_simulation.Entities.HasTransform(state.Entity))
        {
            Vector2 position = _simulation.Entities.GetTransform(state.Entity).Position;
            _updates.StageEquipment(state, position);
            _combat.QueueSkillCast(position, Vector2.UnitX, state.Session.PlayerNetworkId, (byte)SkillCatalog.VitalSurgeId);
        }

        return true;
    }
}
