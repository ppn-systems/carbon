// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using System.Threading.Tasks;
using Carbon.Abstractions.World.Travel;
using Carbon.Application.World;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Testing;

namespace Carbon.Host.Tests;

/// <summary>Asks for a journey and lets the ticks run through its preparation (ADR-187).</summary>
internal static class JourneySteps
{
    /// <summary>Longer than the longest preparation shipped.</summary>
    public const int LongestTicks = 6 * TestWorld.TickRate;

    /// <summary>
    /// The answer of the request; of a prepared journey that took place, where the traveller then stands. One that was
    /// refused or broken stays <see cref="WorldTransferOutcome.Told"/>.
    /// </summary>
    public static async Task<WorldTransferOutcome> JourneyAsync(
        this WorldDirectory directory, ulong connectionId, string target, int tileX, int tileY)
    {
        AuthoritativeWorld from = directory.ResolveForConnection(connectionId);
        _ = from.Features.Players.TryGetByConnection(connectionId, out PlayerState? before);
        Vector2 stood = before is null ? default : from.Simulation.Entities.GetTransform(before.Entity).Position;
        WorldTransferOutcome outcome = await directory.SubmitPortalInteractAsync(connectionId, target, tileX, tileY).ConfigureAwait(true);
        if (!outcome.Told || before is null)
        {
            return outcome;
        }

        for (int tick = 0; tick < LongestTicks && before.Journey is not null; tick++)
        {
            directory.StepFixedTick();
        }

        AuthoritativeWorld now = directory.ResolveForConnection(connectionId);
        if (now.Features.Players.TryGetByConnection(connectionId, out PlayerState? state))
        {
            Vector2 at = now.Simulation.Entities.GetTransform(state.Entity).Position;
            if (!ReferenceEquals(now, from) || Vector2.Distance(at, stood) > 1f)
            {
                return new WorldTransferOutcome(
                    OpStatus.Ok, now.WorldId, now.WorldKind, now.GeneratorKind, TileSize: now.TileSize, PositionX: at.X, PositionY: at.Y);
            }
        }

        return outcome;
    }
}
