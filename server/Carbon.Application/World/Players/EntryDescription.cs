// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Abstractions.World;
using Carbon.Application.World.Hosting;
using Carbon.Contracts.Common;
using Carbon.Progression.Serialization;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Players;

/// <summary>The answer a player who entered gets. Under the world lock.</summary>
internal sealed class EntryDescription(
    string worldId,
    WorldSurface surface,
    IWorldClock clock,
    WorldSimulation simulation,
    WorldTraits traits)
{
    /// <summary>Describes <paramref name="state"/> standing at <paramref name="position"/>.</summary>
    public EnterWorldOutcome DescribeLocked(PlayerState state, Vector2 position) =>
        new(
            OpStatus.Ok,
            state.Session.PlayerNetworkId,
            surface.Seed,
            AuthoritativeWorld.GeneratorVersion,
            surface.TileSize,
            surface.Frequency,
            position.X,
            position.Y,
            clock.CurrentTick,
            surface.TickRate,
            state.SourceCharacter.Look,
            state.Session.SelectedHotbarSlot,
            state.Power,
            state.Potential,
            simulation.Entities.GetHealth(state.Entity).Current,
            state.Stats.MaxHealth,
            state.CurrentMana,
            state.Stats.MaxMana,
            state.CurrentStamina,
            state.Stats.MaxStamina,
            state.Stats.Defense,
            (byte)state.SourceCharacter.Class,
            state.SourceCharacter.Flags,
            (ulong)state.Progression.UnlockedSkillMask,
            CharacterProgressionBinaryCodec.GetOrSerializeShared(state.Progression),
            worldId,
            traits.Kind,
            traits.GeneratorKind)
        {
            OwnerId = state.OwnerId,
        };
}
