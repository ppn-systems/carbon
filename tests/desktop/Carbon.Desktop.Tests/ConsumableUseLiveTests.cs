// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using System.Reflection;
using System.Threading.Tasks;
using Carbon.Contracts.Entities;
using Carbon.Data.Registry;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Networking.Player;
using Carbon.Desktop.Networking.Session;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Maps.Biomes;
using Carbon.Maps.Data;
using Carbon.Maps.Hydrology;
using Carbon.Progression.Skills;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>A consumable used through the client, answered by the server's own rule.</summary>
[Collection(LiveHostGroup.Name)]
public sealed class ConsumableUseLiveTests
{
    private const uint WhirlwindScroll = 222U;
    private const ushort Whirlwind = 1;

    [Fact]
    public async Task Scroll_OfALearnedSkill_RaisesItByOneRank()
    {
        LiveHero hero = await LiveHero.EnterAsync(
            bag => bag.SetSlot(0, new ItemSlot(WhirlwindScroll, 10)),
            progression => progression.SetSkillRank(Whirlwind, 1),
            power: 1_000_000_000UL).ConfigureAwait(true);
        await using (hero.ConfigureAwait(true))
        {
            hero.Client.Growth.GetSkillRank(Whirlwind).Should().Be(1);

            _ = hero.Client.TryTriggerPrimaryAction(hero.Client.LocalPlayerInterpolatedPosition + new Vector2(32f, 0f));

            (await hero.StepUntilAsync(() => hero.Client.Growth.GetSkillRank(Whirlwind) == 2).ConfigureAwait(true))
                .Should().BeTrue("the server raises a learned skill (ADR-080)");
        }
    }

    [Fact]
    public async Task Potion_DuringItsCooldown_IsNeitherPlayedNorSent()
    {
        LiveHero hero = await LiveHero.EnterAsync(bag => bag.SetSlot(0, new ItemSlot(Id("mana_tonic"), 5))).ConfigureAwait(true);
        await using (hero.ConfigureAwait(true))
        {
            Vector2 aim = hero.Client.LocalPlayerInterpolatedPosition + new Vector2(32f, 0f);
            _ = hero.Client.TryTriggerPrimaryAction(aim);
            hero.Client.Waits.Cooldown(ItemUseRules.PotionWaitId).Should().Be(ConsumableCooldown.PotionSeconds);
            (await hero.StepUntilAsync(() => !hero.Client.Pose.Action.IsActive).ConfigureAwait(true)).Should().BeTrue();

            _ = hero.Client.TryTriggerPrimaryAction(aim);

            hero.Client.Pose.Action.IsActive.Should().BeFalse("the click is within the cooldown");
            hero.Client.Waits.Cooldown(ItemUseRules.PotionWaitId).Should().BeInRange(0.01f, 1.4f, "a stats push keeps the count and the click does not restart it");
        }
    }

    [Fact]
    public async Task SkillTraining_TheServerRefuses_IsSaid()
    {
        LiveHero hero = await LiveHero.EnterAsync(_ => { }).ConfigureAwait(true);
        await using (hero.ConfigureAwait(true))
        {
            List<HudNotice> notices = [];
            hero.Client.Events.DrainHudNotifications(notices);
            notices.Clear();

            _ = hero.Client.Growth.TrySkillTraining(0UL, Whirlwind, SkillTrainingOp.Cancel);
            _ = await hero.StepUntilAsync(() =>
                {
                    hero.Client.Events.DrainHudNotifications(notices);
                    return notices.Count > 0;
                }).ConfigureAwait(true);

            notices.Should().Contain(HudNotice.Warning(GameText.Get("skill_master.refused")), "nothing is in training");
        }
    }

    [Fact]
    public async Task SkillKey_WhileRiding_SaysSkillsCannotBeUsed()
    {
        LiveHero hero = await LiveHero.EnterAsync(
            bag => bag.SetSlot(0, new ItemSlot(Id("forest_stag"), 1, InstanceId: 1, Durability: 800f)),
            progression => progression.SetSkillRank(Whirlwind, 1)).ConfigureAwait(true);
        await using (hero.ConfigureAwait(true))
        {
            await hero.StepAsync(30).ConfigureAwait(true);
            List<HudNotice> notices = [];
            hero.Client.Events.DrainHudNotifications(notices);
            notices.Clear();

            hero.Client.TryCastSkill(Whirlwind, hero.Client.LocalPlayerInterpolatedPosition).Should().BeFalse();

            hero.Client.Events.DrainHudNotifications(notices);
            notices.Should().Contain(HudNotice.Warning(GameText.Get("hud.skills.no_cast_riding")));
        }
    }

    [Fact]
    public async Task SkillKey_AboardABoat_SaysSkillsCannotBeUsed()
    {
        LiveHero hero = await LiveHero.EnterAsync(
            bag => bag.SetSlot(0, new ItemSlot(403U, 1, InstanceId: 1, Durability: 100f)),
            progression => progression.SetSkillRank(Whirlwind, 1)).ConfigureAwait(true);
        await using (hero.ConfigureAwait(true))
        {
            await hero.StepAsync(10).ConfigureAwait(true);
            ReplicatedWorld world = (ReplicatedWorld)typeof(MultiplayerSession)
                .GetField("_world", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(hero.Client)!;
            Vector2 at = hero.Client.LocalPlayerInterpolatedPosition;
            MapTile deep = new(BiomeKind.ShallowWater, WaterDepth.ToElevation(WaterDepth.ShallowFrom + 0.01f), 0.5f, 0.5f, false, 0);
            for (int y = -3; y <= 3; y++)
            {
                for (int x = -3; x <= 3; x++)
                {
                    world.ChunkWorld!.LayTile((int)MathF.Floor(at.X / 32f) + x, (int)MathF.Floor(at.Y / 32f) + y, deep);
                }
            }

            List<HudNotice> notices = [];
            hero.Client.Events.DrainHudNotifications(notices);
            notices.Clear();

            hero.Client.TryCastSkill(Whirlwind, at).Should().BeFalse();

            hero.Client.Events.DrainHudNotifications(notices);
            notices.Should().Contain(HudNotice.Warning(GameText.Get("hud.skills.no_cast_boat")));
        }
    }

    [Fact]
    public async Task SkillKey_ForASkillThatCannotBeSent_CastsNothingAndUsesNoItem()
    {
        LiveHero hero = await LiveHero.EnterAsync(bag => bag.SetSlot(0, new ItemSlot(Id("mana_tonic"), 5))).ConfigureAwait(true);
        await using (hero.ConfigureAwait(true))
        {
            // Loading refuses such a skill, so it is put into the client's catalog by hand.
            const ushort Unsendable = 110;
            hero.Client.Skills.Current.TryGet(Whirlwind, out SkillDefinition? known).Should().BeTrue();
            object document = Private(hero.Client.Skills, "_document").GetValue(hero.Client.Skills)!;
            Private(document, "_current").SetValue(
                document, new DefinitionRegistry<ushort, SkillDefinition>([known! with { Id = Unsendable }]));
            LocalPlayerState local = (LocalPlayerState)Private(hero.Client, "_local").GetValue(hero.Client)!;
            local.Growth.Progression.SetSkillRank(Unsendable, 1);
            float mana = local.Vitals.Mana;
            List<HudNotice> notices = [];
            hero.Client.Events.DrainHudNotifications(notices);
            notices.Clear();

            hero.Client.TryCastSkill(Unsendable, hero.Client.LocalPlayerInterpolatedPosition).Should().BeFalse();

            hero.Client.Events.DrainHudNotifications(notices);
            notices.Should().BeEmpty();
            local.Vitals.Mana.Should().Be(mana);
            hero.Client.Waits.Cooldown(Unsendable).Should().Be(0f);
            hero.Client.Pose.Action.IsActive.Should().BeFalse();
        }
    }

    private static FieldInfo Private(object target, string name) =>
        target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!;

    private static uint Id(string code) => ItemRules.LoadShippedDefaults().ItemCatalog.ResolveId(code);
}

