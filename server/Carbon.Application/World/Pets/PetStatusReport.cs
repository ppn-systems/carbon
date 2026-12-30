// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.World.Snapshots.Entities;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Pets;
using Carbon.Application.World.Replication;
using Carbon.Application.World.Replication.Messages.Combat;
using Carbon.Contracts.Entities.Pets;
using Carbon.Creatures.Pets;

namespace Carbon.Application.World.Pets;

/// <summary>Tells an owner about the stable and the pet that is out. Call under the world lock.</summary>
internal sealed class PetStatusReport
{
    private readonly TimeProvider _time;
    private readonly OutboundTickBuffer _outbound;

    public PetStatusReport(TimeProvider time, OutboundTickBuffer outbound)
    {
        _time = time;
        _outbound = outbound;
    }

    public void QueueLocked(PlayerState state, PetRules rules)
    {
        PetNews news = state.Companion.News;
        PetRoster roster = state.Pets;
        PetSlotList slots = default;
        long now = _time.GetUtcNow().ToUnixTimeMilliseconds();
        for (int i = 0; i < roster.Count; i++)
        {
            PetRecord pet = roster[i];
            _ = rules.TryGetTrait(pet.Species, out PetTrait trait);
            slots[i] = new PetSlotSnapshot(
                pet.Species,
                trait,
                pet.Level,
                pet.Experience,
                rules.ExperienceToNext(pet.Level),
                (byte)MathF.Ceiling(pet.Fullness),
                (byte)MathF.Ceiling(pet.Health * 100f),
                (uint)Math.Max(0L, pet.KnockedOutUntilMs - now));
        }

        _outbound.Pending.PetStatuses.Add(new OutboundPetStatus(
            state.Session.ConnectionId,
            new PetStatusSnapshot(
                news.Result,
                news.Presence,
                unchecked((byte)roster.ActiveSlot),
                state.Companion.Body.NetworkId,
                news.Hint.HasValue,
                news.Hint?.X ?? 0f,
                news.Hint?.Y ?? 0f,
                roster.Count,
                slots)));
        news.Sent();
    }
}
