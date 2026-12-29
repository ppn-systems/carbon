// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.IO;
using System.Linq;
using Carbon.Application.World.Fishing;
using Carbon.Contracts.Adventures.Fishing;
using Carbon.Contracts.Common;
using Carbon.Economy.Fishing;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>What those who see an angler are told (ADR-153): the partner stands beside the fisher.</summary>
public sealed partial class FishingWorldTests
{
    [Fact]
    public void Onlookers_AreToldTheThrowAndTheEnd_AndTheAnglerIsNot()
    {
        Fixture f = new(partner: true);
        f.Cast().Should().Be(OpStatus.Ok);
        f.StepToBite();
        f.World.TryFishingReel(Conn).Should().Be(OpStatus.Ok);
        f.Step(1);
        f.LandFish();

        f.Sink.AnglersSeen.Should().OnlyContain(seen => seen.Recipients.SequenceEqual(new[] { PartnerConn }));
        f.Sink.AnglersSeen.Should().OnlyContain(seen => seen.NetworkId == f.HeroNetworkId && seen.TileX == f.WaterX && seen.TileY == f.StandY);
        f.Sink.AnglersSeen.Select(seen => seen.Cast).Should().Equal(SeenCast.Thrown, SeenCast.Fighting, SeenCast.Landed);
    }

    [Fact]
    public void AnAnglerWithNobodyNear_StagesNothingForOthers()
    {
        Fixture f = new();
        f.Cast().Should().Be(OpStatus.Ok);
        f.StepToBite();
        f.World.TryFishingReel(Conn).Should().Be(OpStatus.Ok);
        f.Step(1);
        f.LandFish();

        f.Sink.AnglersSeen.Should().BeEmpty();
    }

    [Fact]
    public void NothingSentToAnOnlooker_DiffersBetweenAWaitAndABite()
    {
        // The same world twice: once the fish bites, once the wait is longer than the test.
        List<string> biting = ToTheOnlooker(minWaitSeconds: 6, out int bites);
        List<string> waiting = ToTheOnlooker(minWaitSeconds: 60, out int none);

        bites.Should().Be(1, "the first world had a bite to hide");
        none.Should().Be(0);
        biting.Should().Equal(waiting);
    }

    /// <summary>Well beyond the view of 24 tiles.</summary>
    private const int FarTiles = 60;

    // Every message to the partner tick by tick, from the cast to a few ticks short of the end of the window.
    private static List<string> ToTheOnlooker(int minWaitSeconds, out int bites)
    {
        string wait = File.ReadAllText(Path.Combine(s_configDir, FishingTable.FileName)).Replace(
            "\"minWaitSeconds\": 6, \"maxWaitSeconds\": 12",
            $"\"minWaitSeconds\": {minWaitSeconds}, \"maxWaitSeconds\": {minWaitSeconds}",
            System.StringComparison.Ordinal);
        TranscriptSink sink = new();
        Fixture f = new(partner: true, fishingJson: wait, sink: sink);
        f.Cast().Should().Be(OpStatus.Ok);
        for (int i = 0; i < (6 * TickRate) + (WindowTicks / 2); i++)
        {
            sink.Note("tick", i);
            f.Step(1);
        }

        string[] lines = sink.Text.Split('\n');
        bites = lines.Count(line => line.StartsWith($"SendFishingChangedEvent {Conn} {FishingPhase.Bite} ", System.StringComparison.Ordinal));
        // What goes to the angler alone is theirs to know; what names both or the partner is compared.
        return [.. lines.Where(line => IsFor(line, PartnerConn) || line.StartsWith("tick", System.StringComparison.Ordinal))];
    }

    private static bool IsFor(string line, ulong connection)
    {
        string[] parts = line.Split(' ');
        return parts.Length > 1 && (parts[1] == $"{connection}" || (parts[1].StartsWith('[') && parts[1].Trim('[', ']', ',').Split(',').Contains($"{connection}")));
    }

    [Theory]
    [InlineData("walking_in")]
    [InlineData("joining")]
    public void WhoeverArrivesLate_SeesTheLineLying_AfterTheSpawn(string how)
    {
        TranscriptSink sink = new();
        Fixture f = new(partner: how == "walking_in", sink: sink);
        if (how == "walking_in")
        {
            f.MovePartner(FarTiles);
            f.Step(2);
        }

        f.Cast().Should().Be(OpStatus.Ok);
        f.Step(2);
        int before = sink.Text.Split('\n').Length;

        if (how == "walking_in")
        {
            f.MovePartner(0);
        }
        else
        {
            f.Join();
        }

        f.Step(3);

        string[] since = [.. sink.Text.Split('\n').Skip(before - 1)];
        string[] seen = [.. since.Where(line => line.StartsWith("SendAnglerSeenEvent", System.StringComparison.Ordinal))];
        seen.Should().Equal($"SendAnglerSeenEvent [{PartnerConn},] {f.HeroNetworkId} {SeenCast.Lying} {f.WaterX} {f.StandY} 0 None");
        int spawn = System.Array.FindIndex(since, line => line.StartsWith($"SendEntityEnteredViewEvent {PartnerConn} ", System.StringComparison.Ordinal) &&
            line.Contains($"{f.HeroNetworkId}", System.StringComparison.Ordinal));
        spawn.Should().BeInRange(0, System.Array.IndexOf(since, seen[0]) - 1, "the angler is spawned before their line is told of");
    }

    [Fact]
    public void WhoeverArrivesAsTheLineEnds_IsNotToldOfOne()
    {
        TranscriptSink sink = new();
        Fixture f = new(partner: true, sink: sink);
        f.MovePartner(FarTiles);
        f.Step(2);
        f.Cast().Should().Be(OpStatus.Ok);
        f.Step(2);

        f.MovePartner(0);
        f.SetHealth(50f);
        f.Step(3);

        sink.Text.Should().NotContain("SendAnglerSeenEvent");
    }

    [Fact]
    public void TheFishIsNamedToOthers_OnlyOnceItIsLanded()
    {
        Fixture f = new(partner: true);
        f.Cast().Should().Be(OpStatus.Ok);
        f.StepToBite();
        f.Sink.AnglersSeen.Should().OnlyContain(seen => seen.ItemId == 0);

        f.World.TryFishingReel(Conn).Should().Be(OpStatus.Ok);
        f.Step(1);
        f.Sink.AnglersSeen.Should().OnlyContain(seen => seen.ItemId == 0, "a contest names no fish either");
        f.LandFish();

        f.Sink.AnglersSeen[^1].Cast.Should().Be(SeenCast.Landed);
        f.Sink.AnglersSeen[^1].ItemId.Should().Be((ushort)f.LastStatus().ItemId).And.NotBe(0);
    }

    [Fact]
    public void AQuitterInAFight_LeavesNoLineBehind()
    {
        Fixture f = new(partner: true);
        f.Hero.LastCombatDamageTick = f.World.CurrentTick;
        f.Cast().Should().Be(OpStatus.Ok);
        f.Step(5);

        f.World.LeaveWorld(Conn).Should().BeTrue();
        f.World.Players.TryGetByNetworkId(f.HeroNetworkId, out Carbon.Application.World.Players.PlayerState? lingering).Should().BeTrue();
        lingering!.IsLingering.Should().BeTrue("the fight holds them there");
        f.Step(1);

        lingering.Fishing.IsActive.Should().BeFalse();
        f.Sink.AnglersSeen.Select(seen => seen.Cast).Should().Equal(SeenCast.Thrown, SeenCast.CalledOff);
    }

    [Theory]
    [InlineData(FishingPhase.Waiting, FishingPhase.Missed, SeenCast.Empty)]
    [InlineData(FishingPhase.Bite, FishingPhase.Missed, SeenCast.GotAway)]
    [InlineData(FishingPhase.Bite, FishingPhase.Caught, SeenCast.Landed)]
    [InlineData(FishingPhase.Waiting, FishingPhase.Cancelled, SeenCast.CalledOff)]
    [InlineData(FishingPhase.Bite, FishingPhase.Cancelled, SeenCast.CalledOff)]
    [InlineData(FishingPhase.Fighting, FishingPhase.Caught, SeenCast.Landed)]
    [InlineData(FishingPhase.Fighting, FishingPhase.Lost, SeenCast.GotAway)]
    [InlineData(FishingPhase.Fighting, FishingPhase.Cancelled, SeenCast.CalledOff)]
    public void EveryEnd_LooksLikeWhatItWas(FishingPhase before, FishingPhase result, SeenCast seen) =>
        EndSeenByOthers.Of(before, result).Should().Be(seen);

    [Fact]
    public void EightAnglers_CastingAndReelingBesideEachOther_AllocateNothingInATick()
    {
        Fixture f = new(anglers: 8, sink: new TestSinks());
        f.Step(1800);
        ulong[] anglers = [.. f.Anglers];
        AllocationResult window = AllocationProbe.Measure(300, warmupIterations: 60, _ =>
        {
            foreach (ulong connection in anglers)
            {
                f.World.TryFishingCast(connection, f.WaterX, f.StandY);
                f.World.TryFishingReel(connection);
            }

            f.World.StepFixedTick();
        });

        window.BytesPerIteration.Should().BeLessThanOrEqualTo(
            ServerTickAllocationTests.MaxBytesPerTick, $"telling seven others of eight casts and ends must not allocate ({window})");
    }
}
