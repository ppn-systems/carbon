// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.AI.Steering;
using Carbon.Creatures.Definitions;
using Carbon.Creatures.Scaling;
using Carbon.Simulation.World;

namespace Carbon.Creatures.Fighting;

/// <summary>
/// How one fighter keeps its distance: the way back, the band a shooter holds and its circling. The way back is probed
/// at most once, on the first question that needs it, so one of these lives for one fighter's tick.
/// </summary>
internal ref struct RangeKeeping
{
    private const float RetreatSpeedFactor = 0.8f;
    private const float ProbeDistance = 24f;
    private const float ApproachSpeedFactor = 0.6f;
    private const float StrafeGroundDistance = 16f;

    private readonly WorldSimulation _world;
    private readonly ref readonly Fighter _fighter;
    private readonly float _preferredRange;
    private bool _probed;
    private bool _canRetreat;
    private Vector2 _retreat;

    public RangeKeeping(WorldSimulation world, in Fighter fighter, float preferredRange)
    {
        _world = world;
        _fighter = ref fighter;
        _preferredRange = preferredRange;
    }

    /// <summary>Gets a value indicating whether it fights from a distance.</summary>
    public readonly bool KeepsDistance => _fighter.Behavior.Role != MonsterRole.Melee;

    /// <summary>Gets the velocity of backing off; zero when cornered.</summary>
    public Vector2 Retreat
    {
        get
        {
            this.Probe();
            return _retreat;
        }
    }

    /// <summary>Whether there is a way back.</summary>
    public bool CanRetreat()
    {
        this.Probe();
        return _canRetreat;
    }

    /// <summary>
    /// Whether a shooter holds its fire to get back into its band: it only shoots from inside it unless cornered, so each
    /// shot does not cost ground.
    /// </summary>
    public bool HoldsFire() =>
        this.KeepsDistance && _fighter.Distance < _preferredRange - _fighter.Behavior.RangeTolerance && this.CanRetreat();

    /// <summary>The velocity that holds the band: in, out, or around the target.</summary>
    public Vector2 HoldBand()
    {
        Vector2 direction = _fighter.Direction;
        MonsterBehaviorDefinition behavior = _fighter.Behavior;
        if (direction == Vector2.Zero)
        {
            return Vector2.Zero;
        }

        if (_fighter.Distance > _preferredRange + behavior.RangeTolerance)
        {
            return direction * (_fighter.Speed * ApproachSpeedFactor);
        }

        if (_fighter.Distance < _preferredRange - behavior.RangeTolerance)
        {
            return this.Retreat;
        }

        return behavior.StrafeSpeedFactor <= 0f ? Vector2.Zero : this.Circle();
    }

    // Around the target, by the next open way when this side is closed or leads onto ground it cannot stand on.
    private readonly Vector2 Circle()
    {
        float side = _fighter.Side;
        Vector2 tangent = new Vector2(-_fighter.Direction.Y, _fighter.Direction.X) * side;
        SteeredBody body = SteeredBody.Of(_world.Entities, _fighter.Entity, _fighter.Position) with { GroundReach = StrafeGroundDistance };
        return OpenDirection.TryFind(_world, in body, tangent, ProbeDistance, -side, out Vector2 way)
            ? way * (_fighter.Speed * _fighter.Behavior.StrafeSpeedFactor * MonsterRankSkill.Of(_fighter.Monster.Rank).Agility)
            : Vector2.Zero;
    }

    private void Probe()
    {
        if (_probed)
        {
            return;
        }

        _probed = true;
        SteeredBody body = SteeredBody.Of(_world.Entities, _fighter.Entity, _fighter.Position);
        _canRetreat = OpenDirection.TryFind(_world, in body, -_fighter.Direction, ProbeDistance, _fighter.Side, out Vector2 way);
        _retreat = _canRetreat ? way * (_fighter.Speed * RetreatSpeedFactor) : Vector2.Zero;
    }
}
