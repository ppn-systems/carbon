// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.World.Admin;
using Carbon.Application.Parties;
using Carbon.Application.World;
using Carbon.Application.World.Actors;
using Carbon.Application.World.Players;
using Carbon.Application.World.Projectiles;
using Carbon.Application.World.Replication.Messages;
using Carbon.Application.World.Replication.Sending;
using Carbon.Combat.Attacks;
using Carbon.Combat.Statuses;
using Carbon.Abstractions.World.Snapshots;
using Carbon.Contracts.Adventures.Fishing;
using Carbon.Contracts.Common.Seasons;
using Carbon.Contracts.Common.Worlds;
using Carbon.Contracts.Entities.Death;
using Carbon.Contracts.Entities.Duels;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Entities.Vitals;
using Carbon.Contracts.Social.Parties;
using Carbon.Creatures;
using Carbon.Creatures.Scaling;
using Carbon.Creatures.Spawning;
using Carbon.Economy;
using Carbon.Economy.Currency;
using Carbon.Economy.Loot;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Enchanting;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Hydrology;
using Carbon.Maps.Props;
using Carbon.Primitives.Random;
using Carbon.Progression.Characters;
using Carbon.Progression.Actors;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Survival.Components;
using Carbon.Survival.Config;
using Carbon.Survival.Food;
using Carbon.Testing;

namespace Carbon.Host.Tests.ScriptedRun;

/// <summary>
/// What follows a blow: a party that kills and is killed, a player who is hurt, and every way of dying and standing up.
/// After each step the scene writes the bags and, for each player, the roll nonce, the loot pity, both carries and the
/// party's loot turn, so that a change in the order of a draw shows.
/// </summary>
internal sealed class FallScene(TranscriptSink text, ManualClock clock, GameEconomy economy)
{
    private const ulong Ada = 6001UL;
    private const ulong Ben = 6002UL;
    private const ulong Cat = 6003UL;
    private const ulong Dan = 6004UL;

    private readonly ServiceTranscriptSink _services = new(text);
    private readonly Dictionary<ulong, Guid> _ids = [];
    private ulong _nextFake = 800_000UL;

    public async Task PlayAsync(ICollection<string> marks)
    {
        static string Config(string file) => File.ReadAllText(Path.Combine(GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)!, file));
        NeedsConfig needs = NeedsConfig.LoadFromJson(Config("needs.json"));
        CreatureContent creatures = TestCreatures.WithoutWanderers();
        Carbon.Application.World.Entropy.GameplayEntropy entropy = TestGameplayEntropy.Create(342UL);
        AuthoritativeWorld world = TestWorld.Create(text, d => d with
        {
            Economy = economy,
            Creatures = creatures,
            NeedsConfig = needs,
            FoodCatalog = FoodCatalog.LoadFromJson(Config("food.json"), needs.FoodMax),
            Entropy = entropy,
            Time = clock,
        });
        ScriptNotices notices = new(_services);
        PartyParts parties = new(new PartyRules(), _services, notices, static _ => "overworld", time: clock);
        world.Shared.Notices.Set(notices);
        world.Shared.Parties.Set(parties.Roster);
        ScriptStage stage = new(clock, world.StepFixedTick, answered: _services.Flush);
        ScriptCast cast = new(clock, economy, scene: 7);

        Vector2 spawn = world.DefaultSpawnWorldPosition;
        int x = (int)MathF.Floor(spawn.X / 32f);
        int y = (int)MathF.Floor(spawn.Y / 32f);
        for (int ty = y - 12; ty <= y + 16; ty++)
        {
            for (int tx = x - 16; tx <= x + 60; tx++)
            {
                bool water = ty <= y - 5;
                world.Chunks.LayTile(tx, ty, water
                    ? new MapTile(BiomeKind.ShallowWater, WaterDepth.ToElevation(0.16f), 0.5f, 0.5f, false, 0)
                    : new MapTile(BiomeKind.LushPlains, 0.5f, 0.5f, 0.5f, false, 0));
            }
        }

        Vector2 stand = ScriptStage.Centre(x, y);
        ItemSlot thorny = cast.Item("iron_chestplate") with { Enchantments = new ItemEnchantments(15UL | (5UL << 8), 1) };
        CharacterRecord Make(string name, Vector2 at, params (int Slot, ItemSlot Item)[] more) => cast.Character(
            name, "overworld", at, 5_000L,
            [
                (0, cast.Item("wood_sword")), (1, cast.Item("cooked_meat", 30)), (2, cast.Item("wood_rod")), (3, cast.Item("wood_boat")),
                (4, cast.Item("brown_horse")), .. more,
            ]);

        foreach ((ulong connection, CharacterRecord record) in new (ulong, CharacterRecord)[]
                 {
                     (Ada, Make("Ada", stand, (PlayerInventoryLayout.ChestSlot, thorny))),
                     (Ben, Make("Ben", stand + new Vector2(0f, 40f))),
                     (Cat, Make("Cat", stand + new Vector2(0f, 80f))),
                     (Dan, Make("Dan", stand + new Vector2(0f, 160f))),
                 })
        {
            _ids[connection] = record.Id;
            text.Note("enter", world.TryEnterWorld(connection, record));
        }

        stage.Step(2 * TestWorld.TickRate);
        foreach (ulong connection in (ulong[])[Ada, Ben, Cat, Dan])
        {
            ScriptStage.State(world, connection).Wallet.TryCredit(CurrencyKind.Diamond, connection == Dan ? 0L : 20L, CurrencyReason.MonsterLoot, 1UL);
        }

        parties.Service.Command(Ada, PartyAction.Invite, "Ben");
        notices.Answer(Ben, accept: true);
        parties.Service.Command(Ada, PartyAction.Invite, "Cat");
        notices.Answer(Cat, accept: true);
        _services.Flush();

        PlayerState Player(ulong connection) => ScriptStage.State(world, connection);
        Entity Hero(ulong connection) => Player(connection).Entity;

        void Snap(string label)
        {
            _services.Flush();
            foreach (ulong connection in (ulong[])[Ada, Ben, Cat, Dan])
            {
                if (!world.Players.TryGetByConnection(connection, out PlayerState? state))
                {
                    continue;
                }

                text.Note(
                    $"after {label}", connection, state.CombatRollNonce, state.LootPity.KillsSinceDiamond, state.ThornsCarry,
                    state.PartyRewardCarry, parties.Roster.TakeLootTurn(_ids[connection]), state.Power, state.IsDead,
                    state.Wallet.Gold, state.Wallet.Diamonds,
                    world.Simulation.Entities.HasHealth(state.Entity) ? world.Simulation.Entities.GetHealth(state.Entity).Current : -1f);
                ScriptNotes.Bag(text, world, connection);
            }
        }

        void Place(ulong connection, Vector2 at)
        {
            ScriptStage.Move(world, connection, at);
            world.Simulation.Entities.SetVelocity(Hero(connection), new Velocity2D(0f, 0f, 5f));
        }

        void Heal(ulong connection)
        {
            float max = world.Simulation.Entities.GetHealth(Hero(connection)).Max;
            world.Simulation.Entities.SetHealth(Hero(connection), new HealthComponent(max, max));
        }

        void Gather()
        {
            ulong[] everyone = [Ada, Ben, Cat, Dan];
            for (int i = 0; i < everyone.Length; i++)
            {
                if (!world.Players.TryGetByConnection(everyone[i], out PlayerState? state))
                {
                    continue;
                }

                Place(everyone[i], stand + new Vector2(0f, i == 3 ? 160f : i * 40f));
                if (!state.IsDead)
                {
                    Heal(everyone[i]);
                }
            }
        }

        // A monster the script makes, with the record the world keeps of one, so that its rank and gear are chosen.
        (Entity Entity, ulong Id) Fake(
            Vector2 at, MonsterRank rank = MonsterRank.Normal, float health = 100f, ulong reward = 1_000UL, ulong id = 0UL,
            ushort head = 0, ushort chest = 0, ushort weapon = 0)
        {
            id = id == 0UL ? ++_nextFake : id;
            Entity monster = world.Simulation.SpawnNetworkEntity(id, at, 8f);
            world.Simulation.Entities.SetComponent(monster, new HealthComponent(health, health));
            WorldProbe.Actors(world)[id] = new NpcActorProfile(
                EntityKind.Monster, WorldActorCatalog.WildSlime, "slime", 5, at, health, 1f, 8f, 1f, reward, "slime")
            {
                Rank = rank,
                HeadId = head,
                ChestId = chest,
                WeaponId = weapon,
            };
            return (monster, id);
        }

        void Hit(ulong connection, Entity monster, float damage) => _ = world.Features.Combat.ApplyMonsterHits(
            Player(connection), world.Simulation.Entities.GetTransform(Hero(connection)).Position, Vector2.UnitX, [monster], damage,
            isCritical: false, knockbackSpeed: 0f);

        // A first hit and a finishing one, by the same hand.
        void Kill(ulong connection, Entity monster)
        {
            Hit(connection, monster, 40f);
            Hit(connection, monster, 100_000f);
            stage.Step(1);
        }

        int Lying(uint item) => WorldProbe.GroundStackIds(world).Count(id => world.LyingLoot.TryGet(id, out GroundDrop drop) && drop.Item.ItemId == item);

        async Task AdminAsync(WorldAdminActionKind kind, ulong actor, ulong target, long i0 = 0L)
        {
            text.Note($"admin {kind}", await stage.AnswerAsync(
                world.Features.Admin.SubmitAdminActionAsync(new WorldAdminRequest(kind, actor, target, string.Empty, 0f, 0f, i0, 0L, false)))
                .ConfigureAwait(false));
        }

        Vector2 prey = stand + new Vector2(24f, 0f);

        // ---- monsters: a party of three, every rank ----
        foreach (MonsterRank rank in (MonsterRank[])[MonsterRank.Normal, MonsterRank.Champion, MonsterRank.Mythic, MonsterRank.Boss])
        {
            foreach (ulong killer in (ulong[])[Ada, Ben])
            {
                Gather();
                Kill(killer, Fake(prey, rank).Entity);
                Snap($"{rank} killed by {killer}");
            }
        }

        marks.Add($"after Boss killed by {Ben}");

        // One far away, then one dead: the others share as if they were not there.
        Gather();
        Place(Cat, stand + new Vector2(45f * 32f, 0f));
        for (int i = 0; i < 4; i++)
        {
            Kill(Ada, Fake(prey).Entity);
        }

        Snap("one far");
        Gather();
        Player(Ben).IsDead = true;
        for (int i = 0; i < 4; i++)
        {
            Kill(Ada, Fake(prey).Entity);
        }

        Snap("one dead");
        Player(Ben).IsDead = false;

        // Two hurt it, one finishes it.
        Gather();
        (Entity shared, _) = Fake(prey);
        Hit(Dan, shared, 30f);
        Kill(Ben, shared);
        Snap("two hurt it");

        // A blood moon, at night.
        text.Note("admin SetTime", await stage.AnswerAsync(
            world.Features.Admin.SubmitAdminActionAsync(new WorldAdminRequest(WorldAdminActionKind.SetTime, Ada, 0UL, string.Empty, 23f, 0f, 0L, 0L, false)))
            .ConfigureAwait(false));
        await AdminAsync(WorldAdminActionKind.SetNightEvent, Ada, 0UL, (long)Carbon.Contracts.Maps.Environment.NightEventKind.BloodMoon).ConfigureAwait(false);
        WorldEnvironmentSnapshot sky = world.Features.AdminReads.GetEnvironmentSnapshot();
        text.Note($"blood moon {sky.ActiveNightEvent} {sky.NightEventPhase}");
        marks.Add("blood moon BloodMoon Active");
        for (int i = 0; i < 6; i++)
        {
            Gather();
            Kill(Ada, Fake(prey, i % 2 == 0 ? MonsterRank.Normal : MonsterRank.Champion).Entity);
        }

        Snap("blood moon kills");
        await AdminAsync(WorldAdminActionKind.SetNightEvent, Ada, 0UL).ConfigureAwait(false);

        // A worn piece: a monster whose keyed roll lets one fall, at the tick the kill happens.
        uint[] pieces = [cast.Id("iron_chestplate"), cast.Id("wood_sword")];
        Gather();
        ulong lucky = 700_000UL;
        ulong tick = world.CurrentTick;
        while (entropy.KeyAt(tick).CreateRandom(GameplayDomain.MonsterDrop, tick + 17UL, lucky)
                   .NextFloat() >= MonsterEquipmentPolicy.EquippedItemDropChance)
        {
            lucky++;
        }

        int before = pieces.Sum(Lying);
        Kill(Ada, Fake(prey, id: lucky, chest: (ushort)pieces[0], weapon: (ushort)pieces[1]).Entity);
        text.Note($"worn piece fell {pieces.Sum(Lying) > before}");
        marks.Add("worn piece fell True");
        Snap("worn piece");

        // Maps and season tokens fall from the strong ones.
        uint mapId = cast.Id("old_treasure_map");
        uint tokenId = economy.Festivals!.Get(SeasonKindOfTheClock())!.TokenItemId;
        for (int i = 0; i < 6; i++)
        {
            Gather();
            Kill(Ada, Fake(prey, i % 2 == 0 ? MonsterRank.Boss : MonsterRank.Elite).Entity);
        }

        text.Note($"map fell {Lying(mapId) > 0}, token fell {Lying(tokenId) > 0}");
        marks.Add("map fell True, token fell True");
        Snap("map and token");

        // Pulses: one that kills after its caster left the world, one on a monster still standing.
        // The blow leaves the first a sliver of health, so that only the pulse can kill it.
        Gather();
        (Entity burning, _) = Fake(prey, health: 1.02f);
        Hit(Ben, burning, 1f);
        _ = world.Features.StatusEffects.Catalog.TryGetByKey("bleeding", out Carbon.Combat.Statuses.Config.StatusEffectDefinition bleeding);
        _ = world.Features.StatusEffects.Apply(burning, bleeding, Hero(Dan), StatusSource.Skill, 0);
        text.Note($"pulse still to come {world.Simulation.Entities.IsAlive(burning)}");
        marks.Add("pulse still to come True");
        (Entity standing, _) = Fake(prey + new Vector2(16f, 0f), health: 10_000f);
        _ = world.Features.StatusEffects.Apply(standing, bleeding, Hero(Ada), StatusSource.Skill, 0);
        CharacterRecord dan = world.Newest(Make("Dan", stand + new Vector2(0f, 160f)) with { Id = _ids[Dan] });
        Player(Dan).LastCombatDamageTick = 0UL;
        text.Note("leave", world.LeaveWorld(Dan));
        stage.Step(30 * TestWorld.TickRate);
        text.Note($"pulse killed {!world.Simulation.Entities.IsAlive(burning)}");
        marks.Add("pulse killed True");
        Snap("pulses");
        world.Simulation.DespawnEntity(standing);
        _ = WorldProbe.Actors(world).Remove(_nextFake);
        text.Note("back", world.TryEnterWorld(Dan, world.Newest(dan)));
        stage.Step(TestWorld.TickRate);

        // A trap: hurt by a hand first, then bitten to death.
        Gather();
        world.Chunks.Buildings.ForcePlaceStructure(x + 8, y + 8, StructureKind.SpikeTrap);
        (Entity trapped, _) = Fake(ScriptStage.Centre(x + 8, y + 8), health: 5f);
        Hit(Ada, trapped, 1f);
        stage.Step(3 * TestWorld.TickRate);
        text.Note($"trap killed {!world.Simulation.Entities.IsAlive(trapped)}");
        marks.Add("trap killed True");
        Snap("trap");

        // ---- players hurt ----
        Entity Attacker(Vector2 at, byte affixes = 0, ushort monster = 0)
        {
            ScaledMonsterStats stats = new MonsterScaling(creatures.Spawning).Compute(0f, false, creatures.Catalog.GetDefinition(monster));
            Entity born = MonsterFactory.Spawn(
                world.Simulation, creatures.Catalog,
                new MonsterBirth(monster, at, stats, creatures.Spawning.MonsterLayer, creatures.Spawning.TargetLayerMask) { AffixMask = affixes });
            stage.Step(1);
            return born;
        }

        void Blow(Entity monster, ulong connection, float damage) =>
            text.Note("blow", connection, world.Features.MonsterStrikes.ApplyMonsterHit(monster, Hero(connection), damage));

        float Health(ulong connection) => world.Simulation.Entities.GetHealth(Hero(connection)).Current;

        // Thorns and life steal: the carry adds up, the monster heals.
        Gather();
        Vector2 aside = stand + new Vector2(400f, 0f);
        Entity thief = Attacker(aside, affixes: 1);
        world.Simulation.Entities.SetHealth(thief, new HealthComponent(world.Simulation.Entities.GetHealth(thief).Max * 0.5f, world.Simulation.Entities.GetHealth(thief).Max));
        float wounded = world.Simulation.Entities.GetHealth(thief).Current;
        for (int i = 0; i < 8; i++)
        {
            Heal(Ada);
            Blow(thief, Ada, 12f);
            text.Note("thief", world.Simulation.Entities.GetHealth(thief).Current, Player(Ada).ThornsCarry);
        }

        text.Note($"thorns and life steal {Player(Ada).ThornsCarry > 0f}, {world.Simulation.Entities.GetHealth(thief).Current != wounded}");
        marks.Add("thorns and life steal True, True");
        Snap("thorns and life steal");

        // A dodge, god mode, protection.
        DerivedCharacterStats sturdy = Player(Ben).Stats;
        Player(Ben).Stats = sturdy with { Evasion = 10_000f };
        int dodged = 0;
        for (int i = 0; i < 200 && dodged == 0; i++)
        {
            Heal(Ben);
            float unhurt = Health(Ben);
            Blow(thief, Ben, 3f);
            dodged += Health(Ben) == unhurt ? 1 : 0;
        }

        text.Note($"dodged {dodged > 0}");
        marks.Add("dodged True");
        Player(Ben).Stats = sturdy;
        Snap("dodge");
        Heal(Ben);
        Player(Ben).IsGodMode = true;
        Blow(thief, Ben, 30f);
        Player(Ben).IsGodMode = false;
        Player(Ben).ProtectedUntilTick = world.CurrentTick + 100UL;
        Blow(thief, Ben, 30f);
        Player(Ben).ProtectedUntilTick = 0UL;
        Snap("god mode and protection");
        world.Simulation.DespawnEntity(thief);

        // A blow during a meal, a cast line, sleep, a boat and a ride.
        Entity biter = Attacker(aside);
        Gather();
        ref NeedsComponent body = ref world.Simulation.Entities.GetComponent<NeedsComponent>(Hero(Ben));
        body.Food = 10f;
        text.Note("select", world.TrySelectHotbarSlot(Ben, 1));
        stage.Step(TestWorld.TickRate);
        text.Note("eat", world.EnqueueAttackInput(Ben, 0UL, stand + new Vector2(10f, 40f), 1));
        stage.Step(1);
        bool eating = Player(Ben).EatingSlot >= 0;
        float fed = Health(Ben);
        Blow(biter, Ben, 30f);
        text.Note($"eating {eating}", Player(Ben).EatingSlot, fed, Health(Ben));
        stage.Step(2);
        text.Note($"meal stopped {eating && Player(Ben).EatingSlot < 0}");
        marks.Add("meal stopped True");
        Snap("meal");

        Gather();
        Place(Cat, ScriptStage.Centre(x, y - 4));
        text.Note("select", world.TrySelectHotbarSlot(Cat, 2));
        stage.Step(TestWorld.TickRate);
        text.Note("cast", world.TryFishingCast(Cat, x, y - 6));
        stage.Step(2);
        bool cast_ = Player(Cat).Fishing.Phase != FishingPhase.None;
        Blow(biter, Cat, 3f);
        stage.Step(1);
        text.Note($"line cut {cast_ && Player(Cat).Fishing.Phase == FishingPhase.None}");
        marks.Add("line cut True");
        Snap("line");

        Gather();
        world.Chunks.Buildings.ForcePlaceStructure(x + 4, y + 6, StructureKind.WoodBed);
        Place(Cat, ScriptStage.Centre(x + 4, y + 7));
        stage.Step(2);
        text.Note($"rest {world.TrySetResting(Cat, true)}", Player(Cat).RestMode);
        stage.Step(2 * TestWorld.TickRate);
        RestMode rested = Player(Cat).RestMode;
        Blow(biter, Cat, 3f);
        text.Note($"woken {rested != RestMode.None && Player(Cat).RestMode == RestMode.None}");
        marks.Add("woken True");
        Snap("sleep");

        Gather();
        Place(Ben, ScriptStage.Centre(x + 6, y - 9));
        text.Note("select", world.TrySelectHotbarSlot(Ben, 3));
        this.Walk(world, stage, Ben, new Vector2(1f, 0f), TestWorld.TickRate);
        text.Note($"sailing {Player(Ben).BoatMovingSeconds > 0f}");
        marks.Add("sailing True");
        Blow(biter, Ben, 3f);
        Snap("boat");

        Gather();
        Place(Ada, ScriptStage.Centre(x + 6, y + 3));
        text.Note("select", world.TrySelectHotbarSlot(Ada, 4));
        this.Walk(world, stage, Ada, new Vector2(1f, 0f), TestWorld.TickRate);
        text.Note($"riding {Player(Ada).MountMovingSeconds > 0f}");
        marks.Add("riding True");
        Blow(biter, Ada, 3f);
        stage.Step(2);
        Snap("ride");
        stage.Step(8 * TestWorld.TickRate);
        world.Simulation.DespawnEntity(biter);

        // ---- players killed, and both ways of standing up ----
        async Task StandUpAsync(ulong connection, RespawnMode mode)
        {
            Snap($"fallen {connection}");
            text.Note($"respawn {mode}", await stage.AnswerAsync(world.SubmitRespawnAsync(connection, mode)).ConfigureAwait(false));
            stage.Step(2);
            Snap($"stood {connection}");
        }

        bool Fallen(ulong connection, string how)
        {
            bool dead = world.IsPlayerDead(connection);
            text.Note($"{how} killed {dead}");
            marks.Add($"{how} killed True");
            return dead;
        }

        Gather();
        Entity brute = Attacker(prey);
        Blow(brute, Ada, 100_000f);
        stage.Step(1);
        _ = Fallen(Ada, "blow");
        await StandUpAsync(Ada, RespawnMode.InPlaceWithDiamond).ConfigureAwait(false);
        text.Note("protected", Player(Ada).IsProtected(world.CurrentTick));
        Player(Ada).ProtectedUntilTick = 0UL;
        world.Simulation.DespawnEntity(brute);

        // A shot that outlives whoever fired it.
        Gather();
        world.Simulation.Entities.SetHealth(Hero(Ben), new HealthComponent(1f, world.Simulation.Entities.GetHealth(Hero(Ben)).Max));
        Entity shooter = Attacker(stand + new Vector2(120f, 40f), monster: 1);
        Heal(Ben);
        world.Simulation.Entities.SetHealth(Hero(Ben), new HealthComponent(1f, world.Simulation.Entities.GetHealth(Hero(Ben)).Max));
        text.Note("shot", world.Features.MonsterStrikes.LaunchMonsterProjectile(new ProjectileLaunchRequest(
            shooter, stand + new Vector2(100f, 40f), new Vector2(-400f, 0f), 100_000f, creatures.Spawning.TargetLayerMask, 60U, 6f, 0)) != Entity.Null);
        world.Simulation.DespawnEntity(shooter);
        _ = WorldProbe.Actors(world).Remove(_nextFake);
        for (int i = 0; i < TestWorld.TickRate && !world.IsPlayerDead(Ben); i++)
        {
            stage.Step(1);
        }

        _ = Fallen(Ben, "shot");
        await StandUpAsync(Ben, RespawnMode.Sanctuary).ConfigureAwait(false);

        // Bleeding: the pulse that can kill (poison never takes the last point).
        Gather();
        world.Simulation.Entities.SetHealth(Hero(Cat), new HealthComponent(0.5f, world.Simulation.Entities.GetHealth(Hero(Cat)).Max));
        for (int i = 0; i < 5; i++)
        {
            text.Note($"bleeding {world.StatusRules.Apply(Hero(Cat), "bleeding", StatusSource.Monster)}");
        }
        for (int i = 0; i < 20 * TestWorld.TickRate && !world.IsPlayerDead(Cat); i++)
        {
            // Regeneration would outpace the pulse, so the health is held at its last point.
            world.Simulation.Entities.SetHealth(Hero(Cat), new HealthComponent(0.5f, world.Simulation.Entities.GetHealth(Hero(Cat)).Max));
            stage.Step(1);
        }

        _ = Fallen(Cat, "pulse of a status");
        await StandUpAsync(Cat, RespawnMode.Sanctuary).ConfigureAwait(false);

        // Starvation, and a meal under way when it comes.
        Gather();
        ref NeedsComponent starved = ref world.Simulation.Entities.GetComponent<NeedsComponent>(Hero(Ben));
        starved.Food = 0f;
        world.Simulation.Entities.SetHealth(Hero(Ben), new HealthComponent(0.3f, world.Simulation.Entities.GetHealth(Hero(Ben)).Max));
        for (int i = 0; i < 60 * TestWorld.TickRate && !world.IsPlayerDead(Ben); i++)
        {
            stage.Step(1);
        }

        _ = Fallen(Ben, "starvation");
        await StandUpAsync(Ben, RespawnMode.InPlaceWithDiamond).ConfigureAwait(false);
        Player(Ben).ProtectedUntilTick = 0UL;

        // Too few diamonds, and then the free way.
        Gather();
        await AdminAsync(WorldAdminActionKind.KillTarget, Ada, Dan).ConfigureAwait(false);
        _ = Fallen(Dan, "operator");
        await StandUpAsync(Dan, RespawnMode.InPlaceWithDiamond).ConfigureAwait(false);
        text.Note($"too poor {world.IsPlayerDead(Dan)}");
        marks.Add("too poor True");
        await StandUpAsync(Dan, RespawnMode.Sanctuary).ConfigureAwait(false);

        // While the record is held no gold falls.
        Gather();
        long held = Player(Ada).Wallet.Gold;
        world.Features.SaveHolds.Hold(_ids[Ada]);
        await AdminAsync(WorldAdminActionKind.KillTarget, Ben, Ada).ConfigureAwait(false);
        text.Note($"held gold kept {Player(Ada).Wallet.Gold == held}");
        marks.Add("held gold kept True");
        world.Features.SaveHolds.Release(_ids[Ada]);
        await StandUpAsync(Ada, RespawnMode.Sanctuary).ConfigureAwait(false);

        // In a duel.
        Gather();
        stage.Step(12 * TestWorld.TickRate);
        text.Note("duel Invite", await stage.AnswerAsync(
            world.Duels.SubmitDuelCommandAsync(Ada, DuelAction.Invite, Player(Ben).Session.PlayerNetworkId)).ConfigureAwait(false));
        text.Note("duel Accept", await stage.AnswerAsync(
            world.Duels.SubmitDuelCommandAsync(Ben, DuelAction.Accept, Player(Ada).Session.PlayerNetworkId)).ConfigureAwait(false));
        stage.Step(5 * TestWorld.TickRate);
        text.Note($"dueling {world.IsDueling(Ada)}");
        marks.Add("dueling True");
        await AdminAsync(WorldAdminActionKind.KillTarget, Ada, Ben).ConfigureAwait(false);
        _ = Fallen(Ben, "duel");
        await StandUpAsync(Ben, RespawnMode.Sanctuary).ConfigureAwait(false);

        // ---- shots, pulses and the finishing blow of a duel ----
        void Shoot(ulong connection, Vector2 from, Vector2 towards, uint boutId) => text.Note("shot fired", world.Features.Projectiles.Spawn(
            Player(connection).Session.PlayerNetworkId, connection, fromPlayer: true, from, from, Vector2.Normalize(towards - from) * 400f, 0,
            3f, isCritical: false, 60U, new ShotAffliction("bleeding", 1f, 1, 0), boutId: boutId) != Entity.Null);

        bool Afflicted(Entity body) => world.Features.StatusEffects.TryGetBuffer(body, out StatusEffectBuffer buffer) && buffer.ActiveEffects.Length > 0;

        Gather();
        (Entity target, _) = Fake(stand + new Vector2(120f, 0f), health: 10_000f);
        world.Simulation.Entities.SetCollider(target, new Collider2D(ColliderKind.Circle, 8f, false, creatures.Spawning.MonsterLayer, 0U));
        Shoot(Ada, stand + new Vector2(20f, 0f), stand + new Vector2(120f, 0f), 0U);
        stage.Step(TestWorld.TickRate);
        text.Note($"shot afflicted a monster {Afflicted(target)}");
        marks.Add("shot afflicted a monster True");
        world.Simulation.DespawnEntity(target);
        _ = WorldProbe.Actors(world).Remove(_nextFake);
        Snap("shot at a monster");

        Gather();
        world.Simulation.Entities.SetHealth(Hero(Cat), new HealthComponent(0.5f, world.Simulation.Entities.GetHealth(Hero(Cat)).Max));
        Player(Cat).IsGodMode = true;
        _ = world.StatusRules.Apply(Hero(Cat), "bleeding", StatusSource.Monster);
        stage.Step(3 * TestWorld.TickRate);
        text.Note($"god mode outlives a pulse {!Player(Cat).IsDead}", Health(Cat));
        marks.Add("god mode outlives a pulse True");
        Player(Cat).IsGodMode = false;
        world.Features.StatusEffects.Clear(Hero(Cat));
        Snap("god mode pulse");

        async Task DuelAsync()
        {
            Gather();
            stage.Step(12 * TestWorld.TickRate);
            text.Note("duel Invite", await stage.AnswerAsync(
                world.Duels.SubmitDuelCommandAsync(Ada, DuelAction.Invite, Player(Ben).Session.PlayerNetworkId)).ConfigureAwait(false));
            text.Note("duel Accept", await stage.AnswerAsync(
                world.Duels.SubmitDuelCommandAsync(Ben, DuelAction.Accept, Player(Ada).Session.PlayerNetworkId)).ConfigureAwait(false));
            stage.Step(5 * TestWorld.TickRate);
            text.Note($"dueling {world.IsDueling(Ada)}");
        }

        await DuelAsync().ConfigureAwait(false);
        DerivedCharacterStats nimble = Player(Ben).Stats;
        Player(Ben).Stats = nimble with { Evasion = 10_000f };
        bool missed = false;
        for (int i = 0; i < 200 && !missed; i++)
        {
            OutboundKind<OutboundCombatHit> hits = WorldProbe.Outbound(world).Pending.CombatHits;
            int queued = hits.Count;
            bool struck = world.Features.BoutStrikes.StrikeOpponentLocked(
                Player(Ada), Player(Ben), stand, Vector2.UnitY, 1f, isCritical: false, knockbackSpeed: 0f, weaponStrike: true, DamageKind.Physical);

            // Only a dodge leaves a hit of nothing: a lost bout or a blocked line queues none.
            missed = !struck && hits.Count > queued && hits[queued].Damage == 0f &&
                hits[queued].DefenderNetworkId == Player(Ben).Session.PlayerNetworkId;
        }

        text.Note($"duel strike avoided {missed}");
        marks.Add("duel strike avoided True");
        Player(Ben).Stats = nimble;
        Shoot(Ada, stand, stand + new Vector2(0f, 40f), Player(Ada).Bout!.BoutId);
        stage.Step(TestWorld.TickRate);
        text.Note($"shot afflicted an opponent {Afflicted(Hero(Ben))}", Health(Ben));
        marks.Add("shot afflicted an opponent True");
        world.Simulation.Entities.SetHealth(Hero(Ben), new HealthComponent(1.5f, world.Simulation.Entities.GetHealth(Hero(Ben)).Max));
        _ = world.Features.StatusEffects.Catalog.TryGetByKey("bleeding", out Carbon.Combat.Statuses.Config.StatusEffectDefinition cut);
        _ = world.Features.StatusEffects.Apply(Hero(Ben), cut, Hero(Ada), StatusSource.Skill, 0);
        for (int i = 0; i < 20 * TestWorld.TickRate && world.IsDueling(Ben); i++)
        {
            world.Simulation.Entities.SetHealth(Hero(Ben), new HealthComponent(
                MathF.Min(1.5f, Health(Ben)), world.Simulation.Entities.GetHealth(Hero(Ben)).Max));
            stage.Step(1);
        }

        text.Note($"pulse ended the duel {!world.IsDueling(Ben) && !Player(Ben).IsDead}", Health(Ben));
        marks.Add("pulse ended the duel True");
        Snap("duel by pulse");

        await DuelAsync().ConfigureAwait(false);
        Shoot(Ada, stand, stand + new Vector2(0f, 40f), Player(Ada).Bout!.BoutId + 1000U);
        stage.Step(TestWorld.TickRate);
        world.Simulation.Entities.SetHealth(Hero(Ben), new HealthComponent(1f, world.Simulation.Entities.GetHealth(Hero(Ben)).Max));
        _ = world.Features.BoutStrikes.StrikeOpponentLocked(
            Player(Ada), Player(Ben), stand, Vector2.UnitY, 100_000f, isCritical: false, knockbackSpeed: 85f, weaponStrike: false, DamageKind.Physical);
        stage.Step(2);
        text.Note($"strike ended the duel {!world.IsDueling(Ben) && !Player(Ben).IsDead}");
        marks.Add("strike ended the duel True");
        Snap("duel by strike");

        foreach (ulong connection in (ulong[])[Ada, Ben, Cat, Dan])
        {
            text.Note("leave", world.LeaveWorld(connection));
        }

        stage.Step(2);
        this.PlayCavern(marks);
    }

    private static SeasonKind SeasonKindOfTheClock() => SeasonKind.Christmas;

    private void Walk(AuthoritativeWorld world, ScriptStage stage, ulong connection, Vector2 direction, int ticks)
    {
        for (int i = 0; i < ticks; i++)
        {
            PlayerState state = ScriptStage.State(world, connection);
            world.EnqueueMoveInput(connection, state.LastClientTick + 1U, direction, sprint: false);
            stage.Step(1);
        }
    }

    // A trap in a cavern that takes the last of a player's health.
    private void PlayCavern(ICollection<string> marks)
    {
        AuthoritativeWorld world = TestWorld.Create(text, d => d with
        {
            WorldKind = WorldKind.Dungeon,
            GeneratorKind = "cavern",
            Economy = economy,
            Creatures = TestCreatures.WithoutWanderers(),
            Entropy = TestGameplayEntropy.Create(343UL),
            Time = clock,
        });
        ScriptStage stage = new(clock, world.StepFixedTick);
        ScriptCast cast = new(clock, economy, scene: 8);
        CharacterRecord delver = cast.Character("Delver", "overworld", Vector2.Zero, 1_000L, (0, cast.Item("wood_sword")));
        text.Note("enter", world.TryEnterWorld(Ada, delver with { WorldId = world.WorldId, CurrentHealth = 100f }));
        PlayerState hero = ScriptStage.State(world, Ada);
        hero.ProtectedUntilTick = ulong.MaxValue;
        Vector2 trap = default;
        for (int cy = -12; cy <= 12 && trap == default; cy++)
        {
            for (int cx = -12; cx <= 12 && trap == default; cx++)
            {
                Chunk2D chunk = world.Chunks.Chunks.GetOrCreate(cx, cy);
                for (int i = 0; i < chunk.Props.Count; i++)
                {
                    if (chunk.Props[i].Type == MapPropKind.FloorSpikeTrap)
                    {
                        trap = chunk.Props[i].WorldPosition;
                        break;
                    }
                }
            }
        }

        hero.ProtectedUntilTick = 0UL;
        world.Simulation.Entities.SetHealth(hero.Entity, new HealthComponent(1f, world.Simulation.Entities.GetHealth(hero.Entity).Max));
        for (int i = 0; i < 3 && !hero.IsDead; i++)
        {
            ScriptStage.Move(world, Ada, trap);
            stage.Step(1);
        }

        text.Note($"cavern hazard killed {hero.IsDead}", hero.CombatRollNonce, hero.Wallet.Gold);
        ScriptNotes.Bag(text, world, Ada);
        marks.Add("cavern hazard killed True");
    }
}
