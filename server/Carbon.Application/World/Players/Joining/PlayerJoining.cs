// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Abstractions.Persistence.Identity;
using Carbon.Application.World.Players.Activities;
using Carbon.Application.World.Players.Entry;
using Carbon.Application.World.Players.Ports;
using Carbon.Application.World.Players.Steps;
using Carbon.Maps.Biomes;

namespace Carbon.Application.World.Players.Joining;

/// <summary>Makes an arrived player part of the world, in this order. Under the world lock.</summary>
internal sealed class PlayerJoining(
    PlayerRestore restore,
    PlayerExploration exploration,
    PlayerRegistration registration,
    PlayerGreeting greeting,
    ICharacterChanges changes,
    Spectators spectators)
{
    /// <summary>Joins the player; a change made on the way in, or before it, is saved.</summary>
    public void JoinLocked(ulong connectionId, PlayerState state, Vector2 position, bool unsaved)
    {
        bool completedTraining = restore.RestoreLocked(connectionId, state);
        CharacterRecord character = state.SourceCharacter;
        BiomeKind biome = exploration.SettleLocked(state, position);
        registration.RegisterLocked(connectionId, state, character);
        greeting.GreetLocked(state, biome);
        if (state.IsSpectator)
        {
            spectators.EnterLocked(state);
        }

        if (unsaved || completedTraining)
        {
            changes.MarkDirty(state, inventoryChanged: false);
        }
    }
}
