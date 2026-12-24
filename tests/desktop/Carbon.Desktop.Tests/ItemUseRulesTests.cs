// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Common;
using Carbon.Combat.Statuses.Config;
using System.Linq;
using System.Numerics;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Desktop.Abstractions.Formatting;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.StatusEffects;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Hud.Inventory;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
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
        SyncedFoodCatalog foods = new();
        foods.Apply(ShippedConfig.Catalog("food", "needs")).Should().BeTrue();
        items.Apply(ShippedConfig.Catalog("items", "recipes", "enhancement", "repair")).Should().BeTrue();
        _world.Foods.Returns(foods);
        _world.LocalPlayerEatProgress.Returns(-1f);
        _world.LocalPlayerMaxFood.Returns(100f);
        _world.LocalPlayerMaxHealth.Returns(100f);
        _world.LocalPlayerMaxMana.Returns(100f);
        _world.LocalPlayerMaxStamina.Returns(100f);
        _world.LocalPlayerHealth.Returns(100f);
        _world.LocalPlayerMana.Returns(100f);
        _world.LocalPlayerStamina.Returns(100f);
        _world.LocalStatusEffects.Returns([]);
        _world.StatusEffectDefinitions.Returns(StatusEffectCatalog.LoadShippedDefaults());
        _world.Skills.Returns(skills);
        _world.Items.Returns(items);
        _world.Progression.Returns(progression);
        _world.LocalPlayerRaceId.Returns((ushort)1);
        _world.LocalPlayerPower.Returns(ulong.MaxValue);
        _world.GetInventorySlot(Arg.Any<int>()).Returns(call => _bag[call.Arg<int>()]);
        _bag[0] = new ItemSlot(WhirlwindScroll, 100);
    }

    [Theory]
    [InlineData(WorldKind.TownHub, true)]
    [InlineData(WorldKind.Dungeon, true)]
    [InlineData(WorldKind.Overworld, false)]
    public void TreasureMap_OutsideTheOverworld_SaysWhereItWorks(WorldKind world, bool refused)
    {
        _world.WorldKind.Returns(world);
        _bag[0] = new ItemSlot(_world.Items.Rules.ItemCatalog.ResolveId("old_treasure_map"), 1);

        this.Refusal().Should().Be(refused ? HudNotice.Warning(GameText.Get("treasure.overworld_only")) : null);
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

    [Theory]
    [InlineData(89f, -1f, null)]
    [InlineData(90f, -1f, "hud.food.too_full")]
    [InlineData(10f, 0.5f, "hud.food.still_eating")]
    public void Food_IsRefusedWhileEatingOrFromTheConfiguredFullness(float food, float eating, string? key)
    {
        this.Hold("bread");
        _world.LocalPlayerFood.Returns(food);
        _world.LocalPlayerEatProgress.Returns(eating);

        this.Refusal().Should().Be(key is null ? null : HudNotice.Warning(GameText.Get(key)));
    }

    [Theory]
    [InlineData("small_health_potion", 99f, 100f, true)]
    [InlineData("small_health_potion", 100f, 0f, false)]
    [InlineData("mana_tonic", 100f, 100f, false)]
    [InlineData("mana_tonic", 100f, 99f, true)]
    [InlineData("night_vision_potion", 100f, 100f, true)]
    [InlineData("home_recall_scroll", 100f, 100f, true)]
    public void Potion_IsRefusedOnlyWhenItWouldChangeNothing(string code, float health, float mana, bool sent)
    {
        this.Hold(code);
        _world.LocalPlayerHealth.Returns(health);
        _world.LocalPlayerMana.Returns(mana);

        this.Refusal().Should().Be(sent ? null : HudNotice.Info(GameText.Get("hud.vitals_full")), "hunger has no say in a potion");
    }

    [Fact]
    public void Antidote_AtFullHealth_IsSentOnlyAgainstPoison()
    {
        this.Hold("antidote_tonic");
        this.Refusal().Should().NotBeNull();

        _world.StatusEffectDefinitions.TryGetByKey("poisoned", out StatusEffectDefinition poison).Should().BeTrue();
        _world.LocalStatusEffects.Returns([new LocalStatusEffect(poison.Id, 1, 5f, 10f, 1f, 0, 0)]);

        this.Refusal().Should().BeNull();
    }

    [Theory]
    [InlineData("small_health_potion", true)]
    [InlineData("home_recall_scroll", true)]
    [InlineData("bread", false)]
    [InlineData("firework_tet", false)]
    public void PotionCooldown_HoldsBackConsumablesButNoMealOrFirework(string code, bool waits)
    {
        this.Hold(code);

        ItemUseRules.WaitsForPotionCooldown(_world, _bag[0].ItemId).Should().Be(waits);
    }

    [Fact]
    public void FoodTag_MarksExactlyTheItemsTheServerEats()
    {
        // The action session tells a meal by the tag, the server by food.json.
        foreach (ItemCatalogEntry item in _world.Items.Rules.ItemCatalog.All)
        {
            item.Tags.Contains("food").Should().Be(_world.Foods.TryGet(_world.Items, item.Id, out _), item.Code);
        }
    }

    [Fact]
    public void HotbarCooldownVeil_SitsOnTheSlotTheWidgetHitTests()
    {
        HotbarWidget widget = new();
        for (int i = 0; i < PlayerInventoryLayout.HotbarCount; i++)
        {
            RectangleF rect = HotbarElement.SlotRect(i, selected: -1, 1280, 720);
            widget.TryHitTestHotbar(new Vector2(rect.X + 1f, rect.Y + 1f), 1280, 720, out byte left).Should().BeTrue();
            widget.TryHitTestHotbar(new Vector2(rect.Right - 1f, rect.Bottom - 1f), 1280, 720, out byte right).Should().BeTrue();
            (left, right).Should().Be(((byte)i, (byte)i));
        }
    }

    private void Hold(string code) => _bag[0] = new ItemSlot(_world.Items.Rules.ItemCatalog.ResolveId(code), 1);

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

