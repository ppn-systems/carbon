// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Concurrent;
using System.Numerics;

namespace Carbon.Application.World.Players.Steps;

/// <summary>
/// The movement input that arrived since the last tick. Network threads add to it; the tick hands each entry to its
/// player, under the world lock.
/// </summary>
internal sealed class PlayerMoveInputs(PlayerRegistry players)
{
    private readonly ConcurrentQueue<MoveInput> _pending = new();

    private readonly record struct MoveInput(ulong ConnectionId, uint ClientTick, Vector2 Direction, bool Sprint, bool Jump);

    /// <summary>Takes one input; safe from any thread.</summary>
    public void Enqueue(ulong connectionId, uint clientTick, Vector2 direction, bool sprint, bool jump) =>
        _pending.Enqueue(new MoveInput(connectionId, clientTick, direction, sprint, jump));

    /// <summary>Gives each living player the latest of their inputs. A jump asked for is kept until a tick takes it.</summary>
    public void DrainLocked()
    {
        while (_pending.TryDequeue(out MoveInput input))
        {
            if (players.TryGetByConnection(input.ConnectionId, out PlayerState? state) && (!state.IsDead || state.IsSpectator))
            {
                state.PendingDirection = input.Direction;
                state.IsPendingSprint = input.Sprint;
                state.IsPendingJump |= input.Jump;
                state.LastClientTick = input.ClientTick;
                state.HasPendingInput = true;
            }
        }
    }
}
