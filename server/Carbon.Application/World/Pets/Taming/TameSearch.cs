// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Abstractions.Social.Parties;
using Carbon.Application.World.Actors;
using Carbon.Application.World.Parties;
using Carbon.Application.World.Players;
using Carbon.Contracts.Entities.Pets;
using Carbon.Creatures.Pets;
using Carbon.Physics.Obstacles;
using Carbon.Physics.Raycast;
using Carbon.Progression.Rewards;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Pets.Taming;

/// <summary>Finds the nearest wild beast in reach that a player may tame (ADR-104 D1). Call under the world lock.</summary>
internal sealed class TameSearch
{
    private readonly Entity[] _scratch = new Entity[32];
    private readonly WorldSimulation _simulation;
    private readonly TameableBeasts _beasts;
    private readonly IWorldPhysics2D _physics;
    private readonly PartyShare _partyShare;
    private readonly float _tileSize;
    private readonly uint _monsterLayer;

    public TameSearch(
        WorldSimulation simulation,
        TameableBeasts beasts,
        IWorldPhysics2D physics,
        PartyShare partyShare,
        float tileSize,
        uint monsterLayer)
    {
        _simulation = simulation;
        _beasts = beasts;
        _physics = physics;
        _partyShare = partyShare;
        _tileSize = tileSize;
        _monsterLayer = monsterLayer;
    }

    public TameFind FindLocked(PlayerState state, PetRules rules)
    {
        bool tooHealthy = false;
        bool notYours = false;
        TameFind best = default;
        Vector2 origin = _simulation.Entities.GetTransform(state.Entity).Position;
        _simulation.Overlaps.Circle(origin, rules.Settings.TameReachTiles * _tileSize, _scratch, out int count, _monsterLayer);
        Span<PartyMemberRef> party = stackalloc PartyMemberRef[PartyRewardSplit.MaxMembers];
        party = party[..(_partyShare.Roster?.CopyMembers(state.Session.CharacterId, party) ?? 0)];
        float bestSq = float.MaxValue;
        for (int i = 0; i < count; i++)
        {
            Entity candidate = _scratch[i];
            if (!_beasts.TryGetLocked(candidate, rules, out ulong networkId, out NpcActorProfile meta))
            {
                continue;
            }

            Vector2 position = _simulation.Entities.GetTransform(candidate).Position;
            if (!LineOfSight.IsClear(_physics, origin, position))
            {
                continue;
            }

            HealthComponent hp = _simulation.Entities.GetHealth(candidate);
            if (hp.Current >= hp.Max * rules.Settings.TameHealthFraction)
            {
                tooHealthy = true;
                continue;
            }

            if (!meta.Tame.Allows(state.Session.CharacterId, party))
            {
                notYours = true;
                continue;
            }

            float distanceSq = Vector2.DistanceSquared(origin, position);
            if (distanceSq < bestSq)
            {
                (best, bestSq) = (new TameFind(candidate, meta.ArchetypeId, networkId, PetResult.None), distanceSq);
            }
        }

        return best.Target.IsValid
            ? best
            : best with { Refusal = notYours ? PetResult.NotYours : tooHealthy ? PetResult.TooHealthy : PetResult.NoTarget };
    }
}
