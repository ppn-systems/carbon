// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Desktop.Abstractions.Formatting;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Items.Containers;
using Carbon.Progression.Skills;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>What the client says before it sends a held item: the server's first unmet requirement, or nothing.</summary>
public sealed class ItemUseRulesTests
{
    private const uint WhirlwindScroll = 222U;

    private readonly IWorldReadModel _world = Substitute.For<IWorldReadModel>();
    private readonly ItemSlot[] _bag = new ItemSlot[64];

    public ItemUseRulesTests()
    {
        SyncedSkillCatalog skills = new();
        SyncedItemCatalog items = new();
        SyncedProgressionConfig progression = new();
        progression.Apply(ShippedConfig.Catalog("progression")).Should().BeTrue();
        _world.Skills.Returns(skills);
        _world.Items.Returns(items);
        _world.Progression.Returns(progression);
        _world.LocalPlayerRaceId.Returns((ushort)1);
        _world.LocalPlayerPower.Returns(ulong.MaxValue);
        _world.GetInventorySlot(Arg.Any<int>()).Returns(call => _bag[call.Arg<int>()]);
        _bag[0] = new ItemSlot(WhirlwindScroll, 100);
    }

    [Fact]
    public void Scroll_OfALearnedSkillBelowTheLastRank_IsSent()
    {
        _world.GetSkillRank(SkillCatalog.WhirlwindId).Returns((byte)3);

        this.Refusal().Should().BeNull();
    }

    [Theory]
    [InlineData("training", "hud.skills.scroll_in_training")]
    [InlineData("race", "hud.skills.scroll_wrong_race")]
    [InlineData("rank", "hud.skills.scroll_max_rank")]
    public void Scroll_Unmet_NamesTheFirstRequirementInTheServersOrder(string unmet, string key)
    {
        // Everything after the named requirement is unmet too: no power and no scrolls.
        _world.LocalPlayerPower.Returns(0UL);
        _bag[0] = new ItemSlot(WhirlwindScroll, 1);
        _world.GetSkillRank(SkillCatalog.WhirlwindId).Returns((byte)(unmet == "rank" ? 7 : 1));
        if (unmet == "training")
        {
            _world.LocalTrainingSkillId.Returns(SkillCatalog.WhirlwindId);
        }

        if (unmet == "race")
        {
            _world.LocalPlayerRaceId.Returns((ushort)999);
        }

        this.Refusal().Should().Be(HudNotice.Warning(GameText.Get(key)));
    }

    [Fact]
    public void Scroll_WithoutThePower_NamesThePowerBeforeTheScrolls()
    {
        _world.LocalPlayerPower.Returns(0UL);
        _bag[0] = new ItemSlot(WhirlwindScroll, 1);
        _world.GetSkillRank(SkillCatalog.WhirlwindId).Returns((byte)1);

        this.Refusal()!.Value.Text.Should().Be(GameText.Format("hud.skills.scroll_need_power", new TextArg("power", this.PowerFor(rank: 2))));
    }

    [Fact]
    public void Scroll_WithTooFewScrolls_SaysHowManyItTakes()
    {
        _bag[0] = new ItemSlot(WhirlwindScroll, 2);
        _world.GetSkillRank(SkillCatalog.WhirlwindId).Returns((byte)1);

        this.Refusal().Should().Be(HudNotice.Warning(GameText.Format("hud.skills.scroll_need_count", new TextArg("count", 3), new TextArg("held", 2))));
    }

    private string PowerFor(byte rank)
    {
        SkillDefinition skill = _world.Skills.Current.GetRequired(SkillCatalog.WhirlwindId);
        _world.Progression.Current!.SkillTraining.TryGetScaled(rank, skill.TrainingTier, out ulong power, out _, out _, out _, out _).Should().BeTrue();
        return PowerNumberFormatter.FormatExact(power);
    }

    private HudNotice? Refusal()
    {
        ItemSlot held = _bag[0];
        return ItemUseRules.Refusal(_world, in held);
    }
}

