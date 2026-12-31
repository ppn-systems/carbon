// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Abstractions.Catalogs;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Character.Skills;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Containers;
using Carbon.Progression.Skills;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>
/// What the scroll and the two skill windows say about the next rank of a skill, as a table. Whirlwind's rank 1 asks
/// 2,000 Power, 10,000 Potential and one scroll; rank 2 asks 50,000, 100,000 and three.
/// </summary>
public sealed class SkillRankAnswersTests
{
    private const uint WhirlwindScroll = 222U;
    private const int Width = 1280;
    private const int Height = 720;

    private readonly IWorldReadModel _world = QuietWorld.For<IWorldReadModel>();
    private readonly SkillDefinition _whirlwind;
    private int _scrolls;

    public SkillRankAnswersTests()
    {
        SyncedSkillCatalog skills = new();
        SyncedProgressionConfig progression = new();
        progression.Apply(ShippedConfig.Catalog("progression")).Should().BeTrue();
        _world.Skills.Returns(skills);
        _world.Progression.Returns(progression);
        _world.Growth.RaceId.Returns((ushort)1);
        _world.GetInventorySlot(Arg.Any<int>()).Returns(
            call => call.Arg<int>() == 0 && _scrolls > 0 ? new ItemSlot(WhirlwindScroll, _scrolls) : default);
        _whirlwind = skills.Current.GetRequired(SkillCatalog.WhirlwindId);
    }

    [Theory]
    [InlineData(0, 2_000UL, 1, false, 1, 0, "")]
    [InlineData(0, 1_999UL, 1, false, 1, 0, "power")]
    [InlineData(0, 1UL, 0, true, 1, 0, "")]
    [InlineData(0, 2_000UL, 0, false, 1, 0, "count")]
    [InlineData(1, 50_000UL, 2, false, 1, 0, "count")]
    [InlineData(1, 50_000UL, 3, false, 1, 0, "")]
    [InlineData(1, 49_999UL, 3, false, 1, 0, "power")]
    [InlineData(7, 800_000_000_000UL, 100, false, 1, 0, "max")]
    [InlineData(7, 1UL, 1, true, 1, 0, "max")]
    [InlineData(0, 2_000UL, 1, false, 2, 0, "race")]
    [InlineData(0, 2_000UL, 1, false, 1, 1, "training")]
    [InlineData(0, 2_000UL, 1, false, 1, 4, "")]
    public void Scroll_ForTheNextRank_SaysAsTheTable(int rank, ulong power, int held, bool creative, int race, int training, string says)
    {
        this.Hero(rank, power, potential: 0UL, creative, race, training);
        _scrolls = held;
        ItemSlot scroll = new(WhirlwindScroll, 1);
        SyncedItemCatalog items = new();
        items.Apply(ShippedConfig.Catalog("items", "recipes", "enhancement", "repair")).Should().BeTrue();
        SyncedFoodCatalog foods = new();
        foods.Apply(ShippedConfig.Catalog("food", "needs")).Should().BeTrue();
        _world.Items.Returns(items);
        _world.Foods.Returns(foods);
        _world.LocalStatusEffects.Returns([]);

        HudNotice? notice = ItemUseRules.Refusal(_world, _world, _world, in scroll);

        string key = says switch
        {
            "power" => "hud.skills.scroll_need_power",
            "count" => "hud.skills.scroll_need_count",
            "max" => "hud.skills.scroll_max_rank",
            "race" => "hud.skills.scroll_wrong_race",
            "training" => "hud.skills.scroll_in_training",
            _ => string.Empty,
        };
        if (key.Length == 0)
        {
            notice.Should().BeNull();
        }
        else
        {
            notice.Should().NotBeNull();
            notice!.Value.Text.Should().StartWith(Carbon.Desktop.Abstractions.Localization.GameText.Get(key).Split('{')[0]);
        }
    }

    // Lacks: the next rank asks for more than the hero has. Power: what it lacks is Power.
    [Theory]
    [InlineData(0, 2_000UL, 10_000UL, false, false, false, "StartTraining")]
    [InlineData(0, 1_999UL, 10_000UL, false, true, true, "None")]
    [InlineData(0, 2_000UL, 9_999UL, false, true, false, "None")]
    [InlineData(0, 1UL, 0UL, true, false, false, "StartTraining")]
    [InlineData(1, 49_999UL, 100_000UL, false, true, true, "None")]
    [InlineData(1, 50_000UL, 99_999UL, false, true, false, "None")]
    [InlineData(1, 50_000UL, 100_000UL, false, false, false, "StartTraining")]
    [InlineData(7, 1UL, 0UL, false, false, false, "None")]
    [InlineData(7, 1UL, 0UL, true, false, false, "None")]
    public void Windows_ForTheNextRank_AnswerAsTheTable(
        int rank, ulong power, ulong potential, bool creative, bool lacks, bool lacksPower, string click)
    {
        this.Hero(rank, power, potential, creative, race: 1, training: 0);
        SkillMasterModalWidget master = new(_world, _world);
        RectangleF button = SkillWindowLayout.For(Width, Height, strip: false).TrainButton;

        SkillMasterModalWidget.ActionKind action = master.TryHandleClick(
            _world, _world, new Vector2(button.X + 1f, button.Y + 1f), Width, Height, out ushort skill);

        master.Chosen!.Id.Should().Be(SkillCatalog.WhirlwindId, "the page opens on the first skill, or the first learned one");
        action.ToString().Should().Be(click);
        skill.Should().Be(click == "None" ? (ushort)0 : SkillCatalog.WhirlwindId);
        SkillNeed need = SkillNeed.Of(_world, _whirlwind, (byte)rank);
        (need.LacksPower || need.LacksPotential).Should().Be(lacks);
        need.LacksPower.Should().Be(lacksPower);
    }

    private void Hero(int rank, ulong power, ulong potential, bool creative, int race, int training)
    {
        _world.Growth.GetSkillRank(SkillCatalog.WhirlwindId).Returns((byte)rank);
        _world.LocalPlayerPower.Returns(power);
        _world.LocalPlayerPotential.Returns(potential);
        _world.IsLocalPlayerCreative.Returns(creative);
        _world.Growth.RaceId.Returns((ushort)race);
        _world.Growth.TrainingSkillId.Returns((ushort)training);
    }
}
