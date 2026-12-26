// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading;
using Carbon.Application.World.Players;
using Carbon.Application.World.StatusEffects;
using Carbon.Combat.Statuses;
using Carbon.Combat.Statuses.Config;

namespace Carbon.Application.World.FastTravel;

/// <summary>
/// The wait between journeys by stone and scroll (ADR-187 D4): a status effect, so that it has an icon with its time and
/// is kept with the character.
/// </summary>
internal sealed class TravelWeariness(Lock gate, PlayerRegistry players, StatusEffectService effects, ushort tickRate)
{
    private const string Key = "travel_weary";

    /// <summary>Gets how long the wait still lasts in milliseconds, 0 when there is none. Call under the world lock.</summary>
    public uint RemainingMilliseconds(PlayerState state) =>
        effects.Catalog.TryGetByKey(Key, out StatusEffectDefinition definition) &&
        effects.TryGetBuffer(state.Entity, out StatusEffectBuffer held) &&
        held.TryGet(definition.Id, out ActiveStatusEffect weary)
            ? weary.Time.RemainingMs(tickRate)
            : 0U;

    /// <summary>Lays the wait on the traveller who arrived; takes the world lock.</summary>
    public void Apply(ulong connectionId)
    {
        lock (gate)
        {
            if (players.TryGetByConnection(connectionId, out PlayerState? state))
            {
                _ = effects.Apply(state.Entity, Key, StatusSource.None);
            }
        }
    }
}
