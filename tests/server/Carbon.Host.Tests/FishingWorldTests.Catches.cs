// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Application.World.Codex;
using Carbon.Application.World.Fishing;
using Carbon.Contracts.Adventures.Fishing;
using Carbon.Contracts.Common;
using Carbon.Economy.Fishing;
using Carbon.Items.Containers;
using Carbon.Progression.Achievements;
using Carbon.Simulation.Fishing;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>Weight, rubbish, bait and records through a real world (ADR-209).</summary>
public sealed partial class FishingWorldTests
{
    [Theory]
    [InlineData("[1, 0, 0, 0]")]
    [InlineData("[1, 1000000, 0, 0]")]
    [InlineData("[1, 0, 1000000, 0]")]
    [InlineData("[1, 0, 0, 1000000]")]
    public void ALandedFish_GivesThePiecesOfItsSize_OneSizeUpWhenPerfect(string sizes)
    {
        Fixture f = new(fishingJson: Rigged(sizes));
        FishFight fight = f.Strike();

        f.LandFish();

        FishSize expected = FishSizes.Raised(fight.Size, fight.State.IsPerfect);
        (FishingPhase _, uint _, uint grams, FishSize size, bool _, uint _) = f.Sink.CatchDetails[^1];
        size.Should().Be(expected);
        grams.Should().Be(fight.Grams);
        f.FishInBag().Should().Be(FishSizes.Pieces(expected));
    }

    [Fact]
    public void BeforeItIsLanded_NothingSentSaysTheWeightOrTheSize()
    {
        Fixture f = new(partner: true);
        _ = f.Strike();
        f.Step(2 * TickRate);

        f.Sink.CatchDetails.Should().NotBeEmpty()
            .And.OnlyContain(c => c.Grams == 0U && c.Size == FishSize.None && !c.IsRecord);
        f.Sink.AnglerSizes.Should().OnlyContain(size => size == FishSize.None);
    }

    [Fact]
    public void AGiantThatDoesNotFit_LiesWholeAtTheFeet()
    {
        Fixture f = new(fillBag: true, fishingJson: Rigged("[1, 0, 0, 1000000]"));
        FishFight fight = f.Strike();

        f.LandFish();

        f.FishInBag().Should().Be(0);
        f.World.Features.LyingLoot.Entries.ToArray()
            .Where(drop => drop.Item.ItemId == fight.FishId)
            .Select(drop => drop.Item.Quantity)
            .Should().Equal(FishSizes.Pieces(FishSize.Giant));
    }

    [Theory]
    [InlineData(-1, true)]
    [InlineData(0, false)]
    [InlineData(1, false)]
    public void ARecord_IsOnlyAHeavierFishThanTheOneOnFile(int onFileAgainstThisCatch, bool isRecord)
    {
        Fixture f = new();
        f.Hero.Codex.IsHydrated = true;
        FishFight fight = f.Strike();
        _ = f.Hero.Codex.TryRecordFish((ushort)fight.FishId, (uint)(fight.Grams + onFileAgainstThisCatch), out _);

        f.LandFish();

        f.Sink.CatchDetails[^1].IsRecord.Should().Be(isRecord);
        f.Hero.Codex.FishRecords[(ushort)fight.FishId].Should().Be((uint)(fight.Grams + Math.Max(0, onFileAgainstThisCatch)));
    }

    [Fact]
    public void TheFirstOfASpecies_IsKeptButBeatsNothing_AndOutlivesARestart()
    {
        Fixture f = new();
        f.Hero.Codex.IsHydrated = true;
        FishFight fight = f.Strike();

        f.LandFish();
        CharacterCodexRecord saved = CodexBinaryCodec.Serialize(f.Hero.SourceCharacter.Id, f.Hero.Codex);
        PlayerCodexState read = new();
        CodexBinaryCodec.DeserializeInto(saved, read);

        f.Sink.CatchDetails[^1].IsRecord.Should().BeFalse();
        read.FishRecords.Should().ContainSingle().Which.Should().Be(
            new KeyValuePair<ushort, uint>((ushort)fight.FishId, fight.Grams));
        read.TryRecordFish((ushort)fight.FishId, fight.Grams, out _).Should().BeFalse("it is on file");
    }

    [Fact]
    public async Task Rubbish_IsLandedWithoutAContest_AndCountsNowhere()
    {
        string always = Shipped().Replace(
            "\"Shore\": 0.18, \"Shallow\": 0.135, \"Medium\": 0.09, \"Deep\": 0.05, \"Abyss\": 0.03",
            "\"Shore\": 0.5, \"Shallow\": 0.5, \"Medium\": 0.5, \"Deep\": 0.5, \"Abyss\": 0.5",
            StringComparison.Ordinal)
            // The highest chance, doubled by the rod: every bite is rubbish.
            .Replace("\"rubbish\": 0.8", "\"rubbish\": 2", StringComparison.Ordinal);
        string treasure = (await File.ReadAllTextAsync(Path.Combine(s_configDir, "treasure.json")).ConfigureAwait(true))
            .Replace("\"fishingMapChance\": 0.0012", "\"fishingMapChance\": 1", StringComparison.Ordinal);
        Fixture f = new(fishingJson: always, treasureJson: treasure);
        AchievementProbe achievements = new();
        f.World.Shared.Achievements.Set(achievements.Ledger);
        f.Hero.Codex.IsHydrated = true;
        f.Cast().Should().Be(OpStatus.Ok);
        f.StepToBite();

        f.World.TryFishingReel(Conn).Should().Be(OpStatus.Ok);
        f.World.StepFixedTick();

        f.Statuses().Should().Equal(FishingPhase.Waiting, FishingPhase.Bite, FishingPhase.Caught);
        uint caught = f.LastStatus().ItemId;
        s_economy.Fishing!.Rubbish.ToArray().Should().Contain(caught);
        f.Hero.Inventory.CountItem(caught).Should().Be(1);
        f.Slot(0).Durability.Should().Be(59f, "rubbish wears the rod");
        f.Sink.FishFights.Should().BeEmpty();
        f.Hero.Codex.FishRecords.Should().BeEmpty();
        f.World.GroundLootItemIds.Should().BeEmpty("rubbish brings up no map");
        (await achievements.CountAsync(f.Hero.SourceCharacter.Id, AchievementCounter.Fished).ConfigureAwait(true)).Should().Be(0U);
    }

    [Fact]
    public void Bait_IsSpentByTheBite_NotByTheCast()
    {
        Fixture f = new();
        uint worm = f.Carry(5, "worm_bait", 3);

        f.Cast().Should().Be(OpStatus.Ok);
        f.Step(1);
        f.Hero.Inventory.CountItem(worm).Should().Be(3, "a cast has only put it on");
        f.Sink.CatchDetails[^1].BaitId.Should().Be(worm);
        f.StepToBite();

        f.Hero.Inventory.CountItem(worm).Should().Be(2);
    }

    [Fact]
    public void Bait_OfACastThatIsCalledOff_StaysInTheBag()
    {
        Fixture f = new();
        uint worm = f.Carry(5, "worm_bait", 3);
        f.Cast().Should().Be(OpStatus.Ok);
        f.Step(5);

        f.World.TrySelectHotbarSlot(Conn, 1).Should().Be(OpStatus.Ok);
        f.Step(13 * TickRate);

        f.Hero.Inventory.CountItem(worm).Should().Be(3);
    }

    [Fact]
    public void Bait_IsTheFirstInTheBag_UntilNoneIsLeft()
    {
        Fixture f = new();
        uint worm = f.Carry(2, "worm_bait", 1);
        uint heavy = f.Carry(12, "heavy_bait", 1);

        f.Cast().Should().Be(OpStatus.Ok);
        f.StepToBite();
        (f.Hero.Inventory.CountItem(worm), f.Hero.Inventory.CountItem(heavy)).Should().Be((0, 1));
        f.World.TrySelectHotbarSlot(Conn, 1).Should().Be(OpStatus.Ok);
        f.Step(1);
        f.World.TrySelectHotbarSlot(Conn, 0).Should().Be(OpStatus.Ok);
        f.Sink.FishingStatuses.Clear();
        f.Cast().Should().Be(OpStatus.Ok);
        f.StepToBite();

        f.Hero.Inventory.CountItem(heavy).Should().Be(0);
        f.Sink.FishingStatuses.Clear();
        f.Step(2 * TickRate);
        f.Cast().Should().Be(OpStatus.Ok);
        f.Step(1);
        f.Sink.CatchDetails[^1].BaitId.Should().Be(0U, "none is left");
    }

    [Fact]
    public void ABeastsBait_IsNotFishingBait()
    {
        Fixture f = new();
        uint taming = f.Carry(2, "taming_bait", 3);

        f.Cast().Should().Be(OpStatus.Ok);
        f.StepToBite();

        f.Sink.CatchDetails.Should().OnlyContain(c => c.BaitId == 0U);
        f.Hero.Inventory.CountItem(taming).Should().Be(3);
    }

    private static string Shipped() => File.ReadAllText(Path.Combine(s_configDir, FishingTable.FileName));

    // The wood rod draws only the sizes given, and brings up no rubbish.
    private static string Rigged(string sizes) => Shipped().Replace(
        "\"sizes\": [171, 12, 12, 5], \"rubbish\": 0.8",
        $"\"sizes\": {sizes}, \"rubbish\": 0",
        StringComparison.Ordinal);

    private sealed partial class Fixture
    {
        /// <summary>Puts <paramref name="count"/> of an item into a bag slot and returns its id.</summary>
        public uint Carry(int slot, string code, int count)
        {
            uint itemId = s_economy.ItemRules.ItemCatalog.ResolveId(code);
            this.Hero.Inventory.SetSlot(slot, new ItemSlot(itemId, count));
            return itemId;
        }
    }
}
