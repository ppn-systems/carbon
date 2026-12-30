// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using System.Threading;
using Carbon.Abstractions.Persistence.Identity;
using Carbon.Abstractions.World;
using Carbon.Application.World.Players.Entry;
using Carbon.Application.World.Players.Gear;
using Carbon.Contracts.Common;
using Carbon.Contracts.Identity.Characters;

namespace Carbon.Application.World.Players.Joining;

/// <summary>Takes a character into the world. Takes the world lock itself, and sends after releasing it.</summary>
internal sealed class PlayerAdmissionService(
    Lock gate,
    LookChoice looks,
    AdmissionGate admission,
    PlayerArrival arrival,
    PlayerJoining joining,
    EntryDescription description,
    PlayerWelcome welcome)
{
    /// <summary>
    /// Spawns the record. <paramref name="unsaved"/> says the store does not hold it yet. Answers
    /// <see cref="OpStatus.Conflict"/> when a newer record waits here to be saved: the caller reads again.
    /// </summary>
    public EnterWorldOutcome Admit(ulong connectionId, CharacterRecord character, CharacterLook? look, bool unsaved)
    {
        ArgumentNullException.ThrowIfNull(character);
        CharacterRecord given = character;
        unsaved |= looks.TryApply(ref character, look);

        EnterWorldOutcome outcome;
        PlayerState player;
        PlayerWelcome.Sky sky;
        lock (gate)
        {
            if (admission.IsOutdatedLocked(given))
            {
                return new EnterWorldOutcome(OpStatus.Conflict, 0, 0, 0, 0, 0, 0, 0, 0, 0);
            }

            admission.ClearConnectionLocked(connectionId);
            admission.EvictCharacterLocked(character.Id);
            player = arrival.ArriveLocked(connectionId, ref character, out Vector2 position, out bool died, out bool refunded);
            joining.JoinLocked(connectionId, player, position, unsaved || refunded || died);
            sky = welcome.ReadSkyLocked();
            outcome = description.DescribeLocked(player, position);
        }

        welcome.Send(connectionId, player, character.Name, in outcome, in sky);
        return outcome;
    }
}
