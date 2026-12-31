// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Application.World.Core.Combat;
using Carbon.Application.World.Players;
using Carbon.Combat.Cooldowns;
using Carbon.Contracts.Common;
using Carbon.Items.Containers;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Props;
using Carbon.Maps.Streaming;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>
/// The refusals of the harvest key and their order: with two reasons at once the earlier one answers. A refused key
/// neither swings nor pays nor tells; a prop that resists the tool is paid for and told as it stands.
/// </summary>
public sealed class HarvestKeyRefusalTests
{
    private const uint Horse = 440;
    private const float Stamina = 100f;

    [Flags]
    public enum Reason
    {
        None = 0,
        Dead = 1,
        OutOfReach = 2,
        Riding = 4,
        Waiting = 8,
        CastLock = 16,
        NoProp = 32,
        Indestructible = 64,
        Spent = 128,
        TooWeak = 256,
    }

    [Theory]
    [InlineData(Reason.Dead, OpStatus.Forbidden)]
    [InlineData(Reason.OutOfReach, OpStatus.OutOfRange)]
    [InlineData(Reason.Riding, OpStatus.Forbidden)]
    [InlineData(Reason.Waiting, OpStatus.RateLimited)]
    [InlineData(Reason.CastLock, OpStatus.RateLimited)]
    [InlineData(Reason.NoProp, OpStatus.NotFound)]
    [InlineData(Reason.Indestructible, OpStatus.Forbidden)]
    [InlineData(Reason.Spent, OpStatus.RateLimited)]
    [InlineData(Reason.TooWeak, OpStatus.Forbidden)]
    [InlineData(Reason.Dead | Reason.OutOfReach, OpStatus.Forbidden)]
    [InlineData(Reason.OutOfReach | Reason.Riding, OpStatus.OutOfRange)]
    [InlineData(Reason.Riding | Reason.Waiting, OpStatus.Forbidden)]
    [InlineData(Reason.Riding | Reason.NoProp, OpStatus.Forbidden)]
    [InlineData(Reason.Waiting | Reason.NoProp, OpStatus.RateLimited)]
    [InlineData(Reason.CastLock | Reason.NoProp, OpStatus.RateLimited)]
    [InlineData(Reason.Waiting | Reason.Indestructible, OpStatus.RateLimited)]
    [InlineData(Reason.NoProp | Reason.Spent, OpStatus.NotFound)]
    [InlineData(Reason.Indestructible | Reason.Spent, OpStatus.Forbidden)]
    [InlineData(Reason.Spent | Reason.TooWeak, OpStatus.RateLimited)]
    public async Task TryHarvestProp_EachRefusalAndTwoAtOnce_AnswersTheEarlierOne(Reason reasons, OpStatus expected)
    {
        (int x, int y) = TargetOf(reasons);
        ItemSlot held = reasons.HasFlag(Reason.Riding) ? new ItemSlot(Horse, 1, InstanceId: 1, Durability: 120f) : default;
        using RegrowthWorldFixture f = await RegrowthWorldFixture.CreateAsync(RegrowthWorldFixture.Rules(), x, y, held, stamina: Stamina).ConfigureAwait(true);
        PlayerState hero = Arrange(f, reasons);
        float before = hero.CurrentStamina;

        f.World.TryHarvestProp(RegrowthWorldFixture.Conn, x, y).Status.Should().Be(expected);
        bool swung = reasons == Reason.TooWeak;
        float paid = before - hero.CurrentStamina;
        bool waits = Attack(f, hero);
        f.World.StepFixedTick();

        (paid > 0f).Should().Be(swung, "only a swing pays");
        waits.Should().Be(swung || reasons.HasFlag(Reason.Waiting), "only a swing starts the wait");
        f.Sink.PropChanges.FindAll(p => p.TileX == x && p.TileY == y).Should().HaveCount(swung ? 1 : 0, "the key tells a prop that resisted, and nothing when it did not swing");
    }

    [Fact]
    public async Task TryHarvestProp_ByAPlayerWhoIsNotInTheWorld_IsForbidden()
    {
        (int x, int y) = TargetOf(Reason.None);
        using RegrowthWorldFixture f = await RegrowthWorldFixture.CreateAsync(RegrowthWorldFixture.Rules(), x, y, default).ConfigureAwait(true);

        f.World.TryHarvestProp(RegrowthWorldFixture.Conn + 1UL, x + 90, y).Status.Should().Be(OpStatus.Forbidden, "who is not there is told before how far the tile is");
    }

    private static PlayerState Arrange(RegrowthWorldFixture f, Reason reasons)
    {
        f.World.Players.TryGetByConnection(RegrowthWorldFixture.Conn, out PlayerState? hero).Should().BeTrue();
        if (reasons.HasFlag(Reason.OutOfReach))
        {
            f.World.Simulation.Entities.GetTransform(hero!.Entity).Position += new Vector2(20f * RegrowthWorldFixture.TileSize, 0f);
        }

        if (reasons.HasFlag(Reason.Dead))
        {
            hero!.IsDead = true;
        }

        CooldownTracker tracker = f.World.Simulation.Entities.GetAttachmentStore<CooldownTracker>()
            .GetOrAdd(hero!.Entity, static () => new CooldownTracker());
        if (reasons.HasFlag(Reason.Waiting))
        {
            tracker.StartCooldown(AbilityIds.Attack, f.World.CurrentTick, 300U);
        }

        if (reasons.HasFlag(Reason.CastLock))
        {
            tracker.StartCooldown(AbilityIds.ActionLock, f.World.CurrentTick, 300U);
        }

        if (reasons.HasFlag(Reason.Spent))
        {
            hero.CurrentStamina = 0f;
        }

        return hero;
    }

    private static bool Attack(RegrowthWorldFixture f, PlayerState hero) =>
        f.World.Simulation.Entities.GetAttachmentStore<CooldownTracker>().TryGet(hero.Entity, out CooldownTracker? tracker) &&
        !tracker.IsReady(AbilityIds.Attack, f.World.CurrentTick);

    private static (int X, int Y) TargetOf(Reason reasons)
    {
        if (reasons.HasFlag(Reason.NoProp))
        {
            return Find(static (tile, prop) => prop is null && !tile.IsSolid);
        }

        if (reasons.HasFlag(Reason.Indestructible))
        {
            return Find(static (_, prop) => prop is { Type: not MapPropKind.None } found && !found.Destructibility.IsDestructible);
        }

        return reasons.HasFlag(Reason.TooWeak)
            ? RegrowthWorldFixture.FindProp(static p => p.Type == MapPropKind.Boulder, outsideClearing: true)
            : RegrowthWorldFixture.FindProp(static p => MapProp.IsTree(p.Type), outsideClearing: true);
    }

    private static (int X, int Y) Find(Func<MapTile, MapProp?, bool> match)
    {
        ChunkWorld2D mirror = new(new ProceduralWorldGenerator(RegrowthWorldFixture.Seed), RegrowthWorldFixture.TileSize, 0.0008f);
        (int sx, int sy) = mirror.SpawnTile;
        for (int r = 8; r <= 200; r++)
        {
            for (int dy = -r; dy <= r; dy++)
            {
                for (int dx = -r; dx <= r; dx++)
                {
                    if (Math.Max(Math.Abs(dx), Math.Abs(dy)) != r)
                    {
                        continue;
                    }

                    MapProp? prop = mirror.Props.TryGetPropAt(sx + dx, sy + dy, out MapProp p) ? p : null;
                    if (!mirror.Buildings.TryGetStructure(sx + dx, sy + dy, out _) && match(mirror.Chunks.LoadTile(sx + dx, sy + dy), prop))
                    {
                        return (sx + dx, sy + dy);
                    }
                }
            }
        }

        throw new InvalidOperationException("the test seed has no such tile near spawn");
    }
}
