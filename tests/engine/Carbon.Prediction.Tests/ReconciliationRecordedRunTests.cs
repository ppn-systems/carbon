// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Physics.Obstacles;
using Carbon.Physics.Raycast;
using Carbon.Physics.Shapes;
using Carbon.Prediction.Reconciliation;
using Carbon.Simulation.Clock;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.Spatial;
using Carbon.Simulation.World;
using FluentAssertions;
using Xunit;

namespace Carbon.Prediction.Tests;

/// <summary>
/// A predicted walk with a fixed seed, with jumps, a stretch in a boat and a stretch without collision, reconciled
/// against states that agree, disagree and displace. Every bit of what the replay leaves behind is recorded.
/// </summary>
public sealed class ReconciliationRecordedRunTests
{
    private const int Ticks = 900;
    private const int Latency = 6;

    [Fact]
    public void Reconcile_OverARecordedWalk_KeepsEveryBitOfTheReplay()
    {
        Ground ground = new();
        WorldSimulation world = new(tickRate: 30) { WorldPhysics = ground };
        Entity player = world.SpawnEntity(new Vector2(96f, 96f), radius: 7f);
        world.Entities.SetVelocity(player, new Velocity2D(0f, 0f, 5f));
        Collider2D body = SwimmingColliders.AsSwimmer(world.Entities.GetCollider(player));
        world.Entities.SetCollider(player, in body);
        PredictionReconciler reconciler = new();

        Random random = new(272);
        Vector2[] predicted = new Vector2[Ticks + 1];
        Vector2[] speeds = new Vector2[Ticks + 1];
        Vector2 direction = Vector2.UnitX;
        ulong outcomes = Start;
        ulong state = Start;
        int corrections = 0;
        int replayedJumps = 0;
        int displacements = 0;

        for (int tick = 1; tick <= Ticks; tick++)
        {
            bool noClip = tick % 300 >= 240;
            float hull = tick % 200 >= 120 ? 1.6f : 0f;
            ref Collider2D collider = ref world.Entities.GetCollider(player);
            collider = noClip ? CreativeColliders.AsNoClip(collider) : collider with { Mask = collider.Mask == 0U ? body.Mask : collider.Mask };

            if (tick % 20 == 1)
            {
                direction = tick % 140 > 100 ? Vector2.Zero : new Vector2((random.NextSingle() * 2f) - 0.7f, (random.NextSingle() * 2f) - 1f);
            }

            bool jump = random.Next(14) == 0;
            float speed = 180f + (random.Next(3) * 60f);
            JumpComponent before = world.Entities.TryGetComponent(player, out JumpComponent current) ? current : default;
            uint maskBefore = world.Entities.GetCollider(player).Mask;

            world.EnqueueCommand(SimulationCommand.MoveInput(player, direction, speed, jump: jump, hullSpeed: hull));
            world.Tick(new FixedTickArgs((ulong)tick, 1f / 30f, tick / 30.0));
            predicted[tick] = world.Entities.GetTransform(player).Position;
            speeds[tick] = world.Entities.GetVelocity(player).Linear;
            reconciler.RecordPredictedTick(new PredictedTickRecord(
                (uint)tick,
                direction,
                speed,
                predicted[tick],
                speeds[tick],
                Jump: jump,
                HasPreJumpSnapshot: true,
                PreJumpState: before,
                PreColliderMask: maskBefore,
                HullSpeed: hull));

            if (tick <= Latency || tick % 3 != 0)
            {
                continue;
            }

            int acknowledged = tick - Latency;
            Vector2 authoritative = predicted[acknowledged];
            if (random.Next(3) == 0)
            {
                authoritative += new Vector2((random.NextSingle() * 60f) - 30f, (random.NextSingle() * 60f) - 30f);
            }

            ReconciliationOutcome outcome = reconciler.Reconcile((uint)acknowledged, authoritative, speeds[acknowledged], world, player);
            corrections += outcome.WasCorrected ? 1 : 0;
            replayedJumps += outcome.WasCorrected && jump ? 1 : 0;
            outcomes = Add(Add(Add(outcomes, outcome.WasCorrected ? 1 : 0), outcome.CorrectedPosition), outcome.VisualErrorOffset);
            state = Record(state, world, player);

            // While the walker stands, a state for a tick already used up and far off is a displacement.
            if (direction == Vector2.Zero && tick % 9 == 0)
            {
                Vector2 elsewhere = world.Entities.GetTransform(player).Position + new Vector2(-70f, 40f);
                for (int again = 0; again < 2; again++)
                {
                    outcome = reconciler.Reconcile((uint)acknowledged, elsewhere, Vector2.Zero, world, player);
                    displacements += outcome.WasCorrected ? 1 : 0;
                    outcomes = Add(Add(Add(outcomes, outcome.WasCorrected ? 1 : 0), outcome.CorrectedPosition), outcome.VisualErrorOffset);
                    state = Record(state, world, player);
                }
            }
        }

        corrections.Should().BeGreaterThan(20, "the walk is mispredicted often");
        replayedJumps.Should().BeGreaterThan(0, "a jump is replayed");
        displacements.Should().BeGreaterThan(0, "a standing walker is displaced");
        new[] { $"outcomes={outcomes:x16}", $"state={state:x16}" }.Should().Equal("outcomes=18d04ee2e933358f", "state=1f204e9c72e282fe");
    }

    private const ulong Start = 14695981039346656037UL;

    private static ulong Record(ulong hash, WorldSimulation world, Entity player)
    {
        Transform2D transform = world.Entities.GetTransform(player);
        Velocity2D velocity = world.Entities.GetVelocity(player);
        hash = Add(Add(hash, transform.Position), world.Entities.GetPreviousTransform(player).Position);
        hash = Add(Add(hash, velocity.Linear), velocity.Afloat ? 1 : 0);
        hash = Add(hash, unchecked((int)world.Entities.GetCollider(player).Mask));
        if (world.Entities.TryGetComponent(player, out JumpComponent jump))
        {
            hash = Add(Add(hash, jump.ElapsedSeconds), jump.DurationSeconds);
            hash = Add(Add(hash, jump.CooldownRemaining), MathF.Round(jump.VisualHeight, 1));
        }

        // The grid holds the player where the replay put them.
        Span<int> ids = stackalloc int[4];
        CellCoord cell = world.SpatialGrid.WorldToCell(transform.Position);
        world.SpatialGrid.QueryRegion(in cell, in cell, ids, out int count);
        return Add(hash, count);
    }

    private static ulong Add(ulong hash, int value)
    {
        uint bits = unchecked((uint)value);
        for (int i = 0; i < 4; i++)
        {
            hash = unchecked((hash ^ ((bits >> (i * 8)) & 0xFFU)) * 1099511628211UL);
        }

        return hash;
    }

    private static ulong Add(ulong hash, float value) => Add(hash, BitConverter.SingleToInt32Bits(value));

    private static ulong Add(ulong hash, Vector2 value) => Add(Add(hash, value.X), value.Y);

    // Water east of x = 400 that floats a boat, and a ledge along y = 200 that a jumper passes.
    private sealed class Ground : IWorldPhysics2D
    {
        public float GetMoveSpeedMultiplier(Vector2 worldPosition) => worldPosition.X >= 400f ? 0.5f : 1f;

        public bool FloatsHull(Vector2 worldPosition) => worldPosition.X >= 400f;

        public bool ResolveCircleCollision(ref Vector2 position, float radius, out Vector2 pushNormal) =>
            this.ResolveCircleCollision(ref position, radius, uint.MaxValue, out pushNormal);

        public bool ResolveCircleCollision(ref Vector2 position, float radius, uint terrainMask, out Vector2 pushNormal)
        {
            pushNormal = Vector2.Zero;
            if (position.X < radius)
            {
                position.X = radius;
                pushNormal = Vector2.UnitX;
                return true;
            }

            if (!TerrainMask.IsJumping(terrainMask) && position.Y > 200f && position.Y < 215f)
            {
                position.Y = 200f;
                pushNormal = -Vector2.UnitY;
                return true;
            }

            return false;
        }

        public bool ResolveAabbCollision(ref Vector2 position, in Aabb2D localBox, out Vector2 pushNormal)
        {
            pushNormal = Vector2.Zero;
            return false;
        }

        public bool Raycast(in Ray2D ray, out RaycastHit2D hit)
        {
            hit = default;
            return false;
        }
    }
}
