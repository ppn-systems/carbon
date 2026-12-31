// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Application.World.Core;
using Carbon.Application.World.Players.Pets;
using Carbon.Creatures.Pets;
using Carbon.Physics.Obstacles;
using Carbon.Physics.Raycast;
using Carbon.Simulation.ECS;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Pets.Combat;

/// <summary>
/// Which monster a pet goes for: the one its owner is fighting, else the one fighting its owner, and only inside the owner's
/// own reach and sight (ADR-104 D3). Call under the world lock.
/// </summary>
internal sealed class PetPursuit
{
    private readonly WorldSimulation _simulation;
    private readonly LivingMonsters _monsters;
    private readonly IWorldPhysics2D _physics;
    private readonly IWorldClock _clock;
    private readonly float _tileSize;

    public PetPursuit(WorldSimulation simulation, LivingMonsters monsters, IWorldPhysics2D physics, IWorldClock clock, float tileSize)
    {
        _simulation = simulation;
        _monsters = monsters;
        _physics = physics;
        _clock = clock;
        _tileSize = tileSize;
    }

    public Entity Choose(PetAim aim, PetRules rules, Vector2 ownerPosition)
    {
        Entity struck = aim.StruckAt(_clock.CurrentTick);
        if (this.IsInReach(struck, rules, ownerPosition))
        {
            return struck;
        }

        Entity attacker = aim.AttackerAt(_clock.CurrentTick);
        return this.IsInReach(attacker, rules, ownerPosition) ? attacker : Entity.Null;
    }

    private bool IsInReach(Entity monster, PetRules rules, Vector2 ownerPosition)
    {
        if (!_monsters.Includes(monster))
        {
            return false;
        }

        float reach = rules.Settings.EngageTiles * _tileSize;
        Vector2 position = _simulation.Entities.GetTransform(monster).Position;
        return Vector2.DistanceSquared(ownerPosition, position) <= reach * reach && LineOfSight.IsClear(_physics, ownerPosition, position);
    }
}
