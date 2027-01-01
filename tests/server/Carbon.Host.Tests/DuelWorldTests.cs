// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Abstractions.Chat;
using Carbon.Abstractions.Persistence.Identity;
using Carbon.Abstractions.Security;
using Carbon.Abstractions.World;
using Carbon.Application.World;
using Carbon.Application.World.Duels;
using Carbon.Application.World.Pairs;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Activities;
using Carbon.Application.World.Projectiles;
using Carbon.Combat.Duels;
using Carbon.Combat.Statuses;
using Carbon.Contracts.Adventures.Fishing;
using Carbon.Contracts.Common;
using Carbon.Contracts.Common.Worlds;
using Carbon.Contracts.Entities.Duels;
using Carbon.Contracts.Maps.Building;
using Carbon.Creatures.Components;
using Carbon.Economy;
using Carbon.Items.Catalog;
using Carbon.Items.Components;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Progression.Achievements;
using Carbon.Progression.Config;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.World;
using Carbon.Testing;
using FluentAssertions;
using Xunit;
using Xunit.Abstractions;

namespace Carbon.Host.Tests;

/// <summary>Consensual duels through the authoritative world (ADR-084).</summary>
public sealed class DuelWorldTests(ITestOutputHelper output)
{
    private const ulong ConnA = 901UL;
    private const ulong ConnB = 902UL;
    private const ulong ConnC = 903UL;
    private const int TickRate = 30;

    public enum Ending
    {
        LethalHit,
        Forfeit,
        Time,
        Ring,
        Disconnect,
        MonsterHit,
        Transfer,
        Shutdown,
    }

    [Fact]
    public async Task QuitInCombat_WithAnInvitationWaiting_DeclinesIt()
    {
        using Fixture f = await Fixture.CreateAsync().ConfigureAwait(true);
        await f.EnterPairAsync().ConfigureAwait(true);
        (await f.CommandAsync(ConnA, DuelAction.Invite, ConnB).ConfigureAwait(true)).Should().Be(DuelResult.None);
        PlayerState bob = f.Player(ConnB);
        bob.LastCombatDamageTick = f.World.CurrentTick;
        f.Sink.DuelStatuses.Clear();

        f.World.LeaveWorld(ConnB).Should().BeTrue();
        f.Step(1);

        bob.IsLingering.Should().BeTrue();
        f.Sink.DuelStatuses.Should().Contain(s => s.ConnectionId == ConnA && s.Status.Result == DuelResult.Declined);
    }

    [Fact]
    public async Task ADuelist_WithAMount_IsOnFootUntilTheDuelEnds()
    {
        using Fixture f = await Fixture.CreateAsync().ConfigureAwait(true);
        await f.EnterPairAsync(0, (1, new ItemSlot(440U, 1, Durability: 300f))).ConfigureAwait(true);
        bool Unsaddled() => f.World.StatusRules.HasActiveKey(f.Player(ConnA).Entity, MountRules.UnsaddledEffectKey);
        await f.StartFightAsync().ConfigureAwait(true);

        Unsaddled().Should().BeTrue();

        _ = await f.CommandAsync(ConnA, DuelAction.Forfeit, ConnB).ConfigureAwait(true);
        f.Step(2);

        Unsaddled().Should().BeFalse("the duel's end restores the effects held before it");
    }

    [Theory]
    [InlineData(Ending.LethalHit)]
    [InlineData(Ending.Forfeit)]
    [InlineData(Ending.Time)]
    [InlineData(Ending.Ring)]
    [InlineData(Ending.Disconnect)]
    [InlineData(Ending.MonsterHit)]
    [InlineData(Ending.Transfer)]
    [InlineData(Ending.Shutdown)]
    public async Task EveryEnding_RestoresBothFighters_AndGivesTheResult(Ending ending)
    {
        using Fixture f = await Fixture.CreateAsync().ConfigureAwait(true);
        AchievementProbe achievements = new();
        f.World.Shared.Achievements.Set(achievements.Ledger);
        await f.EnterPairAsync().ConfigureAwait(true);
        f.Wound(ConnA, 0.7f);
        f.Wound(ConnB, 0.6f);
        Vitals a = f.VitalsOf(ConnA);
        Vitals b = f.VitalsOf(ConnB);
        PlayerState alice = f.Player(ConnA);
        PlayerState bob = f.Player(ConnB);
        await f.StartFightAsync().ConfigureAwait(true);

        // Something to put back, on both sides.
        f.SetHealth(ConnA, 5f);
        f.SetHealth(ConnB, 5f);
        alice.CurrentMana = 1f;
        bob.CurrentStamina = 1f;

        DuelResult resultA;
        DuelResult? resultB;
        switch (ending)
        {
            case Ending.LethalHit:
                f.AttackUntilOver(ConnA);
                (resultA, resultB) = (DuelResult.Victory, DuelResult.Defeat);
                break;
            case Ending.Forfeit:
                await f.CommandAsync(ConnA, DuelAction.Forfeit, ConnB).ConfigureAwait(true);
                (resultA, resultB) = (DuelResult.Defeat, DuelResult.Victory);
                break;
            case Ending.Time:
                f.Step((ActiveDuel.FightSeconds * TickRate) + 1);
                (resultA, resultB) = (DuelResult.Draw, DuelResult.Draw);
                break;
            case Ending.Ring:
                f.ClearMonsters(); // one out there would call the duel off by hitting
                f.Place(ConnB, ActiveDuel.RingTiles + 2f);
                f.Step((ActiveDuel.ReturnSeconds * TickRate) - 5);
                f.World.DuelTable.Count.Should().Be(1, "five seconds are given to come back");
                f.Step(10);
                (resultA, resultB) = (DuelResult.Victory, DuelResult.Defeat);
                break;
            case Ending.Disconnect:
                f.World.LeaveWorld(ConnB);
                f.Step(1);
                (resultA, resultB) = (DuelResult.Victory, null);
                break;
            case Ending.Transfer:
                f.World.TrySnapshotAndLeaveForTransfer(ConnB, out CharacterRecord? moved, out _, out _).Should().BeTrue();
                moved!.CurrentHealth.Should().Be(b.Health);
                f.Step(1);
                (resultA, resultB) = (DuelResult.Victory, null);
                break;
            case Ending.MonsterHit:
                Vector2 at = f.Position(ConnA);
                _ = f.World.Projectiles.Spawn(at - new Vector2(6f, 0f), new ProjectileState(
                    Entity: default,
                    OwnerNetworkId: 999_999UL,
                    OwnerConnectionId: 0UL,
                    FromPlayer: false,
                    VisualArchetype: 1,
                    Damage: 20f,
                    IsCritical: false,
                    Velocity: new Vector2(90f, 0f),
                    RemainingTicks: 30U,
                    Shooter: at - new Vector2(6f, 0f)));
                for (int i = 0; i < 20 && f.World.DuelTable.Count > 0; i++)
                {
                    f.Step(1);
                }

                (resultA, resultB) = (DuelResult.Cancelled, DuelResult.Cancelled);
                break;
            case Ending.Shutdown:
            default:
                f.World.FailPendingCommands();
                f.World.StepFixedTick();
                (resultA, resultB) = (DuelResult.Cancelled, DuelResult.Cancelled);
                break;
        }

        f.World.DuelTable.Count.Should().Be(0);
        f.Ended(ConnA).Should().Be(resultA);
        if (resultB is { } expected)
        {
            f.Ended(ConnB).Should().Be(expected);
        }

        alice.Bout.Should().BeNull();
        bob.Bout.Should().BeNull();
        if (ending == Ending.MonsterHit)
        {
            f.VitalsOf(ConnA).Health.Should().BeLessThan(a.Health, "the monster's hit counts in full after the restore");
            f.VitalsOf(ConnB).Health.Should().BeApproximately(b.Health, 2f);
        }
        else
        {
            f.VitalsOf(ConnA).Health.Should().BeApproximately(a.Health, 2f);
            f.VitalsOf(ConnA).Mana.Should().BeApproximately(a.Mana, 2f);
            if (ending is not (Ending.Disconnect or Ending.Transfer))
            {
                f.VitalsOf(ConnB).Health.Should().BeApproximately(b.Health, 2f);
                f.VitalsOf(ConnB).Stamina.Should().BeApproximately(b.Stamina, 2f);
            }
        }

        f.Sink.PlayerDeaths.Should().BeEmpty();
        if (ending == Ending.LethalHit)
        {
            (await achievements.CountAsync(f.CharacterId(ConnA), AchievementCounter.DuelsWon).ConfigureAwait(true)).Should().Be(1U);
            (await achievements.CountAsync(f.CharacterId(ConnB), AchievementCounter.DuelsWon).ConfigureAwait(true)).Should().Be(0U);
        }
    }

    [Fact]
    public async Task Refusals_InviteAndAccept_ChangeNothing()
    {
        using Fixture f = await Fixture.CreateAsync().ConfigureAwait(true);
        await f.EnterPairAsync().ConfigureAwait(true);

        (await f.CommandAsync(ConnA, DuelAction.Invite, ConnA).ConfigureAwait(true)).Should().Be(DuelResult.NotFound);
        (await f.CommandAsync(ConnB, DuelAction.Accept, ConnA).ConfigureAwait(true)).Should().Be(DuelResult.NotFound);

        f.Place(ConnB, PairProximity.ReachTiles + 1f);
        (await f.CommandAsync(ConnA, DuelAction.Invite, ConnB).ConfigureAwait(true)).Should().Be(DuelResult.TooFar);
        f.Place(ConnB, 1f);

        f.Player(ConnB).LastCombatDamageTick = f.World.CurrentTick;
        (await f.CommandAsync(ConnA, DuelAction.Invite, ConnB).ConfigureAwait(true)).Should().Be(DuelResult.InCombat);
        f.Player(ConnB).LastCombatDamageTick = 0UL;

        f.Player(ConnB).IsDead = true;
        (await f.CommandAsync(ConnA, DuelAction.Invite, ConnB).ConfigureAwait(true)).Should().Be(DuelResult.Dead);
        f.Player(ConnB).IsDead = false;

        _ = f.World.PlayerTrades.RequestLocked(ConnA, f.Player(ConnB).Session.PlayerNetworkId);
        (await f.CommandAsync(ConnA, DuelAction.Invite, ConnB).ConfigureAwait(true)).Should().Be(DuelResult.Busy, "a trade is open");
        f.World.PlayerTrades.RemovePlayerLocked(ConnA);

        Blocking blocking = new();
        f.World.Shared.BlockList.Set(blocking);
        foreach (ulong blocker in new[] { ConnA, ConnB })
        {
            blocking.Blocker = blocker;
            (await f.CommandAsync(ConnA, DuelAction.Invite, ConnB).ConfigureAwait(true)).Should().Be(DuelResult.Blocked);
        }

        f.World.DuelTable.Count.Should().Be(0, "a refused invitation creates nothing");
    }

    [Fact]
    public async Task Refusals_TownHub_AllowsNoDuel()
    {
        using Fixture f = await Fixture.CreateAsync(WorldKind.TownHub).ConfigureAwait(true);
        await f.EnterPairAsync().ConfigureAwait(true);

        (await f.CommandAsync(ConnA, DuelAction.Invite, ConnB).ConfigureAwait(true)).Should().Be(DuelResult.NotHere);
    }

    [Fact]
    public async Task Invitation_ExpiresAfterTwentySeconds_IsLimitedToThreeAMinute_AndPairsWithOneOnly()
    {
        using Fixture f = await Fixture.CreateAsync().ConfigureAwait(true);
        await f.EnterPairAsync().ConfigureAwait(true);
        await f.EnterAsync(ConnC, "Carol", 1).ConfigureAwait(true);
        f.Place(ConnC, 1.5f);

        (await f.CommandAsync(ConnA, DuelAction.Invite, ConnB).ConfigureAwait(true)).Should().Be(DuelResult.None);
        (await f.CommandAsync(ConnC, DuelAction.Invite, ConnB).ConfigureAwait(true)).Should().Be(DuelResult.Busy);
        f.Step((ActiveDuel.InviteSeconds * TickRate) - 5);
        f.World.DuelTable.Count.Should().Be(1);
        f.Step(10);
        f.World.DuelTable.Count.Should().Be(0);
        f.Ended(ConnB).Should().Be(DuelResult.Expired);

        for (int i = 0; i < 2; i++)
        {
            (await f.CommandAsync(ConnA, DuelAction.Invite, ConnB).ConfigureAwait(true)).Should().Be(DuelResult.None);
            await f.CommandAsync(ConnB, DuelAction.Decline, ConnA).ConfigureAwait(true);
            f.Ended(ConnA).Should().Be(DuelResult.Declined);
        }

        (await f.CommandAsync(ConnA, DuelAction.Invite, ConnB).ConfigureAwait(true)).Should().Be(DuelResult.RateLimited);
        f.Step(40 * TickRate);
        (await f.CommandAsync(ConnA, DuelAction.Invite, ConnB).ConfigureAwait(true)).Should().Be(DuelResult.None);
    }

    [Fact]
    public async Task Challenger_IsForgotten_OnceTheirChallengesNoLongerCount()
    {
        using Fixture f = await Fixture.CreateAsync().ConfigureAwait(true);
        await f.EnterPairAsync().ConfigureAwait(true);
        (await f.CommandAsync(ConnA, DuelAction.Invite, ConnB).ConfigureAwait(true)).Should().Be(DuelResult.None);
        await f.CommandAsync(ConnB, DuelAction.Decline, ConnA).ConfigureAwait(true);
        f.World.DuelRules.ChallengerCount.Should().Be(1, "the challenge still counts against the limit");

        f.Step(61 * TickRate);

        f.World.DuelRules.ChallengerCount.Should().Be(0);
    }

    [Fact]
    public async Task ASwing_AtAnOpponentBehindAWall_ChargesAndHurtsNothing()
    {
        using Fixture f = await Fixture.CreateAsync().ConfigureAwait(true);
        await f.EnterPairAsync().ConfigureAwait(true);
        await f.StartFightAsync().ConfigureAwait(true);
        int tileX = (int)MathF.Floor(f.Position(ConnA).X / 32f);
        int tileY = (int)MathF.Floor(f.Position(ConnA).Y / 32f);
        Vector2 near = new((tileX * 32f) + 26f, (tileY * 32f) + 16f);
        Vector2 far = new(((tileX + 2) * 32f) + 2f, near.Y);
        for (int y = -3; y <= 3; y++)
        {
            f.World.Chunks.Buildings.ForcePlaceStructure(tileX + 1, tileY + y, StructureKind.StoneWall);
        }

        f.World.Simulation.Entities.SetTransform(f.Player(ConnA).Entity, new Transform2D(near));
        f.World.Simulation.Entities.SetTransform(f.Player(ConnB).Entity, new Transform2D(far));
        float stamina = f.Player(ConnA).CurrentStamina = f.Player(ConnA).Stats.MaxStamina;
        float health = f.VitalsOf(ConnB).Health;

        _ = f.World.EnqueueAttackInput(ConnA, 0UL, far, 0);
        f.Step(1);

        f.Player(ConnA).CurrentStamina.Should().Be(stamina);
        f.VitalsOf(ConnB).Health.Should().BeGreaterThanOrEqualTo(health);
    }

    [Fact]
    public async Task LethalPulse_AndStarvation_NeverRunTheDeathPath()
    {
        using Fixture f = await Fixture.CreateAsync().ConfigureAwait(true);
        await f.EnterPairAsync(gold: 500).ConfigureAwait(true);
        Vitals b = f.VitalsOf(ConnB);

        await f.StartFightAsync().ConfigureAwait(true);
        f.SetHealth(ConnB, 0.1f);
        f.ApplyStatus(ConnB, "bleeding", caster: ConnA);
        for (int i = 0; i < 10 * TickRate && f.World.DuelTable.Count > 0; i++)
        {
            f.SetHealth(ConnB, 0.1f); // on the brink whenever the pulse lands, whatever regeneration does
            f.Step(1);
        }

        f.Ended(ConnB).Should().Be(DuelResult.Defeat);
        f.VitalsOf(ConnB).Health.Should().BeApproximately(b.Health, 2f);
        f.World.Simulation.Entities.GetAttachmentStore<StatusEffectBuffer>().TryGet(f.Player(ConnB).Entity, out StatusEffectBuffer? held).Should().BeTrue();
        held!.Count.Should().Be(0, "the bleeding came from the duel");

        await f.StartFightAsync().ConfigureAwait(true);
        f.SetHealth(ConnB, 0.5f);
        ref Carbon.Survival.Components.NeedsComponent needs = ref f.World.Simulation.Entities.GetComponent<Carbon.Survival.Components.NeedsComponent>(f.Player(ConnB).Entity);
        needs.Food = 0f;
        needs.StarvationTimer = 1000f;
        for (int i = 0; i < 30 * TickRate && f.World.DuelTable.Count > 0; i++)
        {
            f.Step(1);
        }

        f.Ended(ConnB).Should().Be(DuelResult.Defeat);
        f.Player(ConnB).IsDead.Should().BeFalse();
        f.Sink.PlayerDeaths.Should().BeEmpty();
        f.Player(ConnB).Wallet.Gold.Should().Be(500, "no gold drops");
    }

    [Fact]
    public async Task ACastRunningWhenTheDuelStarts_IsCalledOff()
    {
        using Fixture f = await Fixture.CreateAsync().ConfigureAwait(true);
        await f.EnterPairAsync().ConfigureAwait(true);
        // A line that only the duel can break: held slot, rod, health and spot all match the fisher's.
        PlayerState alice = f.Player(ConnA);
        byte slot = alice.Session.SelectedHotbarSlot;
        alice.Fishing = new FishingLine
        {
            Phase = FishingPhase.Waiting,
            BiteTick = ulong.MaxValue,
            Slot = slot,
            RodItemId = alice.Inventory.GetSlot(slot).ItemId,
            Still = new StandingStill(f.Position(ConnA), f.VitalsOf(ConnA).Health),
        };
        f.Step(2);
        alice.Fishing.IsActive.Should().BeTrue("the control: nothing else breaks this line");

        (await f.CommandAsync(ConnA, DuelAction.Invite, ConnB).ConfigureAwait(true)).Should().Be(DuelResult.None);
        (await f.CommandAsync(ConnB, DuelAction.Accept, ConnA).ConfigureAwait(true)).Should().Be(DuelResult.None);

        f.Player(ConnA).Fishing.IsActive.Should().BeFalse();
    }

    [Fact]
    public async Task Save_DuringADuel_HoldsTheValuesFromBeforeIt()
    {
        using Fixture f = await Fixture.CreateAsync().ConfigureAwait(true);
        await f.EnterPairAsync().ConfigureAwait(true);
        f.Wound(ConnA, 0.8f);
        Vitals a = f.VitalsOf(ConnA);
        Vitals b = f.VitalsOf(ConnB);
        await f.StartFightAsync().ConfigureAwait(true);
        f.SetHealth(ConnA, 3f);
        f.Player(ConnA).CurrentMana = 2f;
        f.ApplyStatus(ConnA, "poisoned", caster: ConnB);
        f.Player(ConnA).IsPersistenceDirty = true;

        await f.World.FlushDirtyPersistenceAsync().ConfigureAwait(true);
        CharacterRecord flushed = (await f.Characters.FindByIdAsync(f.CharacterId(ConnA)).ConfigureAwait(true))!;
        flushed.CurrentHealth.Should().BeApproximately(a.Health, 2f);
        flushed.CurrentMana.Should().BeApproximately(a.Mana, 2f);
        flushed.StatusEffects.Should().BeNullOrEmpty("the poison came from the duel");

        f.SetHealth(ConnB, 3f);
        f.World.LeaveWorld(ConnB);
        await f.World.FlushDirtyPersistenceAsync().ConfigureAwait(true);
        CharacterRecord left = (await f.Characters.FindByIdAsync(f.CharacterId(ConnB)).ConfigureAwait(true))!;
        left.CurrentHealth.Should().BeApproximately(b.Health, 2f);
    }

    [Fact]
    public async Task Duel_CostsAndRewardsNothing_AndRefusesConsumablesAndPickups()
    {
        using Fixture f = await Fixture.CreateAsync().ConfigureAwait(true);
        uint potion = f.Economy.Items.ResolveId("small_health_potion");
        await f.EnterPairAsync(gold: 250, extraA: (1, new ItemSlot(potion, 3))).ConfigureAwait(true);
        PlayerState alice = f.Player(ConnA);
        PlayerState bob = f.Player(ConnB);
        await f.StartFightAsync().ConfigureAwait(true);
        ItemSlot[] bagA = f.Bag(ConnA);
        ItemSlot[] bagB = f.Bag(ConnB);
        (ulong power, ulong potential) = (alice.Power, alice.Potential);

        f.SetHealth(ConnA, 10f);
        _ = f.World.EnqueueAttackInput(ConnA, 0UL, f.Position(ConnB), 1);
        f.Step(2);
        f.Bag(ConnA)[1].Quantity.Should().Be(3, "a potion cannot be drunk in a duel");
        f.VitalsOf(ConnA).Health.Should().BeLessThan(40f);
        (await f.RespecAsync(ConnA).ConfigureAwait(true)).Should().Be(OpStatus.Forbidden);

        _ = f.World.EnqueueAttackInput(ConnA, 0UL, f.Position(ConnB), 0);
        f.Step(2);
        f.World.TryDropInventoryItem(ConnA, 1, 1).Should().Be(OpStatus.Ok);
        f.Step(1);
        ComponentPool<LootDropComponent> loot = f.World.Simulation.Entities.GetPool<LootDropComponent>();
        loot.EntitySlots.Length.Should().Be(1);
        f.World.Simulation.TryGetNetworkIdentity(f.World.Simulation.Entities.GetEntity(loot.EntitySlots[0]), out NetworkIdentity drop).Should().BeTrue();
        _ = f.World.EnqueuePickupLoot(ConnA, drop.NetworkId);
        f.Step(2 * TickRate);
        loot.EntitySlots.Length.Should().Be(1, "nothing is picked up in a duel, asked for or not");
        bagA = f.Bag(ConnA);

        f.AttackUntilOver(ConnA);

        f.Bag(ConnA).Should().Equal(bagA, "no wear and nothing gained");
        f.Bag(ConnB).Should().Equal(bagB);
        (alice.Power, alice.Potential).Should().Be((power, potential));
        alice.Wallet.Gold.Should().Be(250);
        bob.Wallet.Gold.Should().Be(250);

        // The control: the same drop and the same request do pick up once the duel is over.
        f.Step(5 * TickRate);
        f.World.Simulation.Entities.SetTransform(alice.Entity, new Transform2D(f.World.Simulation.Entities.GetTransform(f.World.Simulation.Entities.GetEntity(loot.EntitySlots[0])).Position));
        _ = f.World.EnqueuePickupLoot(ConnA, drop.NetworkId);
        f.Step(2);
        loot.EntitySlots.Length.Should().Be(0);
    }

    [Fact]
    public async Task Bystander_AndAMonsterInTheLineOfFire_TakeNothing_AndCannotAffectTheFighters()
    {
        using Fixture f = await Fixture.CreateAsync().ConfigureAwait(true);
        await f.EnterPairAsync().ConfigureAwait(true);
        await f.EnterAsync(ConnC, "Carol", 1).ConfigureAwait(true);
        f.Place(ConnB, 1.4f);
        f.Place(ConnC, 0.7f);
        await f.StartFightAsync().ConfigureAwait(true);
        Entity monster = f.SpawnDummyMonster(0.7f);
        float monsterHp = f.World.Simulation.Entities.GetHealth(monster).Current;
        Vitals carol = f.VitalsOf(ConnC);
        float before = f.VitalsOf(ConnB).Health;

        for (int i = 0; i < 3 * TickRate; i++)
        {
            _ = f.World.EnqueueAttackInput(ConnA, 0UL, f.Position(ConnB), 0);
            _ = f.World.EnqueueAttackInput(ConnC, f.Player(ConnA).Session.PlayerNetworkId, f.Position(ConnA), 0);
            _ = f.World.Projectiles.Spawn(
                f.Position(ConnA),
                new ProjectileState(
                    Entity: default,
                    OwnerNetworkId: f.Player(ConnA).Session.PlayerNetworkId,
                    OwnerConnectionId: ConnA,
                    FromPlayer: true,
                    VisualArchetype: 1,
                    Damage: 0f,
                    IsCritical: false,
                    Velocity: new Vector2(240f, 0f),
                    RemainingTicks: 20U,
                    Shooter: f.Position(ConnA)));
            f.Step(1);
        }

        f.VitalsOf(ConnB).Health.Should().BeLessThan(before, "the opponent is hit");
        f.World.Simulation.Entities.GetHealth(monster).Current.Should().Be(monsterHp);
        f.VitalsOf(ConnC).Health.Should().Be(carol.Health);
        f.VitalsOf(ConnA).Health.Should().BeApproximately(f.MaxHealth(ConnA), 2f, "the bystander's strikes reach nobody");
    }

    [Theory]
    [InlineData(1, "copper_sword", "leather_cap", "leather_tunic", "leather_greaves", "leather_boots")]
    [InlineData(20, "iron_sword", "iron_helmet", "iron_chestplate", "iron_leggings", "iron_boots")]
    [InlineData(75, "starfall_greatsword", "stormscale_circlet", "stormscale_mantle", "stormscale_legguards", "stormscale_striders")]
    public async Task EqualFighters_AttackingWithoutPause_LastBetweenEightAndThirtySeconds(int level, string weapon, string head, string chest, string legs, string feet)
    {
        using Fixture f = await Fixture.CreateAsync().ConfigureAwait(true);
        ulong power = level == 1 ? 100UL : ProgressionConfig.LoadShippedDefaults().StagePower.GetStagePowerThreshold(level);
        (ushort, ItemSlot)[] gear = f.Gear(weapon, head, chest, legs, feet);
        await f.EnterAsync(ConnA, "Alice", 0, power, gear).ConfigureAwait(true);
        await f.EnterAsync(ConnB, "Bob", 0, power, gear).ConfigureAwait(true);
        f.Place(ConnB, 1f);
        await f.StartFightAsync().ConfigureAwait(true);
        ulong start = f.World.CurrentTick;

        for (int i = 0; i < 90 * TickRate && f.World.DuelTable.Count > 0; i++)
        {
            _ = f.World.EnqueueAttackInput(ConnA, 0UL, f.Position(ConnB), 0);
            _ = f.World.EnqueueAttackInput(ConnB, 0UL, f.Position(ConnA), 0);
            f.Hold(ConnA, ConnB);
            f.Step(1);
        }

        double seconds = (f.World.CurrentTick - start) / (double)TickRate;
        output.WriteLine($"level {level}: {seconds:F1} s");
        seconds.Should().BeInRange(8d, 30d);
    }

    [Fact]
    public async Task TickWithADuelRunning_AllocatesNothing()
    {
        using Fixture f = await Fixture.CreateAsync().ConfigureAwait(true);
        await f.EnterPairAsync().ConfigureAwait(true);
        await f.StartFightAsync().ConfigureAwait(true);
        f.World.Simulation.Entities.HasHealth(f.Player(ConnA).Entity).Should().BeTrue();
        for (int i = 0; i < 4 * TickRate; i++)
        {
            f.World.DuelRounds.TickLocked();
        }

        f.Sink.DuelStatuses.Clear();
        AllocationResult window = AllocationProbe.Measure(1_000, warmupIterations: 200, _ => f.World.DuelRounds.TickLocked());
        output.WriteLine(window.ToString());

        window.Bytes.Should().Be(0);
    }

    [Fact]
    public void StepFixedTick_WithADuelRunning_StaysWithinTheTickBudget()
    {
        using TickAllocationHarness harness = TickAllocationHarness.Create(players: 2);
        for (int i = 0; i < 600; i++)
        {
            harness.Step();
        }

        harness.World.Players.TryGetByConnection(harness.Connections[0], out PlayerState? first).Should().BeTrue();
        harness.World.Players.TryGetByConnection(harness.Connections[1], out PlayerState? second).Should().BeTrue();
        harness.World.DuelRules.ApplyLocked(harness.Connections[0], DuelAction.Invite, second!.Session.PlayerNetworkId).Should().Be(DuelResult.None);
        harness.World.DuelRules.ApplyLocked(harness.Connections[1], DuelAction.Accept, first!.Session.PlayerNetworkId).Should().Be(DuelResult.None);
        for (int i = 0; i < 300; i++)
        {
            harness.Step();
        }

        AllocationResult window = harness.Measure(600);
        output.WriteLine(window.ToString());

        first.Bout.Should().NotBeNull("the duel ran through the whole window");
        window.BytesPerIteration.Should().BeLessThanOrEqualTo(ServerTickAllocationTests.MaxBytesPerTick);
    }

    private readonly record struct Vitals(float Health, float Mana, float Stamina);

    private sealed class Blocking : IChatBlockList
    {
        public ulong Blocker { get; set; }

        public bool IsBlocking(ulong connectionId, string name) => connectionId == this.Blocker;
    }

    [Fact]
    public async Task ADuel_IsNotOfferedOrAccepted_WhileTheServerCloses()
    {
        using Fixture f = await Fixture.CreateAsync().ConfigureAwait(true);
        await f.EnterPairAsync().ConfigureAwait(true);
        f.World.Doors.IsClosed = true;

        (await f.CommandAsync(ConnA, DuelAction.Invite, ConnB).ConfigureAwait(true)).Should().Be(DuelResult.Cancelled);
        f.Player(ConnA).Bout.Should().BeNull();

        f.World.Doors.IsClosed = false;
        (await f.CommandAsync(ConnA, DuelAction.Invite, ConnB).ConfigureAwait(true)).Should().Be(DuelResult.None);
        f.World.Doors.IsClosed = true;
        (await f.CommandAsync(ConnB, DuelAction.Accept, ConnA).ConfigureAwait(true)).Should().Be(DuelResult.Cancelled);
        f.Player(ConnB).Bout.Should().BeNull("the invitation was not turned into a duel");
    }

    private sealed class Fixture : IDisposable
    {
        private readonly string _dbPath;
        private readonly Dictionary<ulong, Guid> _characters = [];

        private Fixture(string dbPath, CarbonDatabase factory, GameEconomy economy, WorldKind kind)
        {
            _dbPath = dbPath;
            this.Factory = factory;
            this.Economy = economy;
            this.Characters = factory.Characters;
            this.World = TestWorld.Create(this.Sink, d => d with
            {
                WorldSeed = 0UL,
                WorldId = "duel",
                WorldKind = kind,
                GeneratorKind = kind == WorldKind.TownHub ? "skyhaven" : "overworld",
                TickRate = TickRate,
                ChunkDeltaStore = factory.ChunkDeltas,
                CharacterStore = this.Characters,
                WorldRows = factory.WorldRows,
                Economy = economy,
                Entropy = TestGameplayEntropy.Create(1337UL),
                Creatures = TestCreatures.WithoutWanderers(),
            });
        }

        public RecordingOutboundSink Sink { get; } = new();

        public CarbonDatabase Factory { get; }

        public GameEconomy Economy { get; }

        public CharacterStore Characters { get; }

        public AuthoritativeWorld World { get; }

        public static async Task<Fixture> CreateAsync(WorldKind kind = WorldKind.Overworld)
        {
            string dbPath = Path.Combine(Path.GetTempPath(), $"carbon-duel-test-{Guid.NewGuid():N}.db");
            CarbonDatabase factory = CarbonDatabase.CreateInMemory();
            GameEconomy economy = GameEconomy.LoadFromDirectory(GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)!);
            Fixture fixture = new(dbPath, factory, economy, kind);
            await fixture.World.InitializeFromStoreAsync().ConfigureAwait(true);
            return fixture;
        }

        public (ushort, ItemSlot)[] Gear(string weapon, params string[] armor)
        {
            List<(ushort, ItemSlot)> slots = [(0, this.Item(weapon))];
            for (int i = 0; i < armor.Length; i++)
            {
                slots.Add(((ushort)(36 + i), this.Item(armor[i])));
            }

            return [.. slots];
        }

        public async Task EnterPairAsync(long gold = 0, params (ushort, ItemSlot)[] extraA)
        {
            (ushort, ItemSlot)[] gear = this.Gear("copper_sword", "leather_cap", "leather_tunic");
            await this.EnterAsync(ConnA, "Alice", gold, 100UL, [.. gear, .. extraA]).ConfigureAwait(true);
            await this.EnterAsync(ConnB, "Bob", gold, 100UL, gear).ConfigureAwait(true);
            this.Place(ConnB, 1f);
        }

        public Task EnterAsync(ulong conn, string name, ulong power) => this.EnterAsync(conn, name, 0, power, []);

        public async Task EnterAsync(ulong conn, string name, long gold, ulong power, (ushort Slot, ItemSlot Item)[] items)
        {
            Guid accountId = Guid.NewGuid();
            (await this.Factory.Accounts.TryCreateAsync(new AccountRecord(accountId, name.ToLowerInvariant(), name.ToUpperInvariant(), new PasswordVerifier(string.Empty), ManualClock.DefaultStart, false)).ConfigureAwait(true))
                .Should().BeTrue();
            InventoryContainer bag = new(PlayerInventoryLayout.TotalCapacity);
            foreach ((ushort slot, ItemSlot item) in items)
            {
                bag.SetSlot(slot, item);
            }

            CharacterRecord record = new(
                Guid.NewGuid(),
                accountId,
                name,
                power,
                default,
                this.World.DefaultSpawnWorldPosition.X,
                this.World.DefaultSpawnWorldPosition.Y,
                100_000f,
                100_000f,
                0,
                InventoryBinaryCodec.Serialize(bag),
                ManualClock.DefaultStart,
                Gold: gold);
            (await this.Characters.TryCreateAsync(record).ConfigureAwait(true)).Should().BeTrue();
            this.World.TryEnterWorld(conn, record).Status.Should().Be(OpStatus.Ok);
            _characters[conn] = record.Id;
            this.Step(2);
            this.SetHealth(conn, this.MaxHealth(conn));
        }

        public Guid CharacterId(ulong conn) => _characters[conn];

        public PlayerState Player(ulong conn)
        {
            this.World.Players.TryGetByConnection(conn, out PlayerState? state).Should().BeTrue();
            return state!;
        }

        public ItemSlot[] Bag(ulong conn)
        {
            InventoryContainer bag = this.Player(conn).Inventory;
            return [.. Enumerable.Range(0, bag.Capacity).Select(bag.GetSlot)];
        }

        public Vector2 Position(ulong conn) => this.World.Simulation.Entities.GetTransform(this.Player(conn).Entity).Position;

        public void Place(ulong conn, float tilesEast) =>
            this.World.Simulation.Entities.SetTransform(this.Player(conn).Entity, new Transform2D(this.Position(ConnA) + new Vector2(tilesEast * 32f, 0f)));

        // Knockback moves the opponent; the duration test keeps the two in reach.
        public void Hold(ulong anchor, ulong other) => this.Place(other, Vector2.Distance(this.Position(other), this.Position(anchor)) > 40f ? 1f : (this.Position(other).X - this.Position(anchor).X) / 32f);

        public float MaxHealth(ulong conn) => this.World.Simulation.Entities.GetHealth(this.Player(conn).Entity).Max;

        public void SetHealth(ulong conn, float health) =>
            this.World.Simulation.Entities.SetHealth(this.Player(conn).Entity, new HealthComponent(health, this.MaxHealth(conn)));

        public void Wound(ulong conn, float share) => this.SetHealth(conn, this.MaxHealth(conn) * share);

        public Vitals VitalsOf(ulong conn)
        {
            PlayerState state = this.Player(conn);
            return new Vitals(this.World.Simulation.Entities.GetHealth(state.Entity).Current, state.CurrentMana, state.CurrentStamina);
        }

        public void ApplyStatus(ulong conn, string key, ulong caster)
        {
            StatusEffectBuffer buffer = this.World.Simulation.Entities.GetAttachmentStore<StatusEffectBuffer>().GetOrAdd(this.Player(conn).Entity, static () => new StatusEffectBuffer());
            this.World.StatusRules.Apply(this.Player(conn).Entity, key, StatusSource.Skill).Should().BeTrue();
            ActiveStatusEffect applied = buffer.ActiveEffects[^1];
            _ = buffer.RemoveByEffectId(applied.EffectId);
            _ = buffer.ApplyOrRefresh(applied with { Origin = applied.Origin with { Caster = this.Player(caster).Entity } });
        }

        public void ClearMonsters()
        {
            ComponentPool<MonsterComponent> monsters = this.World.Simulation.Entities.GetPool<MonsterComponent>();
            List<Entity> live = [];
            for (int i = 0; i < monsters.EntitySlots.Length; i++)
            {
                live.Add(this.World.Simulation.Entities.GetEntity(monsters.EntitySlots[i]));
            }

            live.ForEach(this.World.Simulation.DespawnEntity);
        }

        public Entity SpawnDummyMonster(float tilesEast)
        {
            Entity monster = this.World.Simulation.SpawnNetworkEntity(555_555UL, this.Position(ConnA) + new Vector2(tilesEast * 32f, 0f), 10f);
            this.World.Simulation.Entities.SetHealth(monster, new HealthComponent(500f, 500f));
            this.World.Simulation.Entities.SetCollider(monster, new Collider2D(ColliderKind.Circle, 10f, false, 2U, uint.MaxValue));
            return monster;
        }

        public void Step(int ticks)
        {
            for (int i = 0; i < ticks; i++)
            {
                this.World.StepFixedTick();
            }
        }

        public async Task<DuelResult> CommandAsync(ulong from, DuelAction action, ulong other)
        {
            Task<WorldMutationOutcome> pending = this.World.Duels.SubmitDuelCommandAsync(from, action, this.Player(other).Session.PlayerNetworkId).AsTask();
            this.Step(1);
            return (DuelResult)(await pending.ConfigureAwait(true)).Revision;
        }

        public async Task<OpStatus> RespecAsync(ulong conn)
        {
            Task<WorldMutationOutcome> pending = this.World.SubmitCharacterRespecAsync(conn).AsTask();
            this.Step(1);
            return (await pending.ConfigureAwait(true)).Status;
        }

        public async Task StartFightAsync()
        {
            (await this.CommandAsync(ConnA, DuelAction.Invite, ConnB).ConfigureAwait(true)).Should().Be(DuelResult.None);
            (await this.CommandAsync(ConnB, DuelAction.Accept, ConnA).ConfigureAwait(true)).Should().Be(DuelResult.None);
            this.Step((ActiveDuel.CountdownSeconds * TickRate) + 1);
            this.Sink.DuelStatuses[^1].Status.Phase.Should().Be(DuelPhase.Fighting);
        }

        public void AttackUntilOver(ulong conn)
        {
            ulong other = conn == ConnA ? ConnB : ConnA;
            for (int i = 0; i < 90 * TickRate && this.World.DuelTable.Count > 0; i++)
            {
                _ = this.World.EnqueueAttackInput(conn, 0UL, this.Position(other), 0);
                this.Player(conn).CurrentStamina = this.Player(conn).Stats.MaxStamina;
                this.Place(other, 1f * (conn == ConnA ? 1f : 0f));
                this.Step(1);
            }

            this.World.DuelTable.Count.Should().Be(0);
        }

        public DuelResult Ended(ulong conn) =>
            !this.Sink.DuelStatuses.Any(s => s.ConnectionId == conn && s.Status.Phase == DuelPhase.Ended) ? DuelResult.None : this.Sink.DuelStatuses.Last(s => s.ConnectionId == conn && s.Status.Phase == DuelPhase.Ended).Status.Result;

        public void Dispose() => File.Delete(_dbPath);

        private ItemSlot Item(string code)
        {
            uint id = this.Economy.Items.ResolveId(code);
            _ = this.Economy.Items.TryGet(id, out ItemCatalogEntry? def);
            return new ItemSlot(id, 1, Durability: def?.MaxDurability ?? 0f);
        }
    }
}
