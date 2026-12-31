// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using System.Threading;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Snapshots.Environment;
using Carbon.Application.World.Players.Entry;
using Carbon.Application.World.Players.Linger;
using Carbon.Contracts.Identity.Characters;

namespace Carbon.Application.World.Players.Joining;

/// <summary>
/// Hands the lingering entity and state of a character to a new connection (ADR-124 D6): no second copy, nothing read
/// from the store. Takes the world lock itself, and sends after releasing it.
/// </summary>
internal sealed class PlayerResumeService(
    Lock gate,
    LingerService linger,
    AdmissionGate admission,
    LingerReattach reattach,
    LingerRefresh refresh,
    EntryDescription description,
    PlayerReturn comeback)
{
    /// <summary>Resumes, or answers <see langword="null"/> when the character does not linger here alive.</summary>
    public EnterWorldOutcome? TryResume(ulong connectionId, Guid characterId, CharacterLook? look)
    {
        EnterWorldOutcome outcome;
        PlayerState player;
        WorldEnvironmentSnapshot sky;
        lock (gate)
        {
            if (linger.Find(characterId) is not { } state)
            {
                return null;
            }

            if (state.IsDead)
            {
                admission.ClearConnectionLocked(state.Session.ConnectionId);
                return null;
            }

            admission.ClearConnectionLocked(connectionId);
            Vector2 position = reattach.ReattachLocked(state, connectionId);
            refresh.RefreshLocked(state, position, look);
            player = state;
            sky = comeback.ReadSkyLocked();
            outcome = description.DescribeLocked(state, position);
        }

        comeback.Send(connectionId, player, in sky);
        return outcome;
    }
}
