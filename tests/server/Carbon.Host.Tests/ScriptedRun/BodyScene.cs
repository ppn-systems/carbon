// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.World.Admin;
using Carbon.Application.World;
using Carbon.Application.World.Players;
using Carbon.Contracts.Entities.Duels;
using Carbon.Creatures;
using Carbon.Creatures.Scaling;
using Carbon.Creatures.Spawning;
using Carbon.Economy;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Survival.Components;
using Carbon.Survival.Config;
using Carbon.Survival.Food;
using Carbon.Testing;

namespace Carbon.Host.Tests.ScriptedRun;

/// <summary>
/// A body's needs and an operator's hand: every way a meal ends, a bed that breaks, starving in a duel and outside, and the
/// operator's acts that the run of the features leaves out.
/// </summary>
internal sealed class BodyScene(TranscriptSink text, ManualClock clock, GameEconomy economy)
{
    private const ulong Ada = 5001UL;
    private const ulong Ben = 5002UL;

    private readonly ServiceTranscriptSink _services = new(text);

    public async Task PlayAsync(ICollection<string> marks)
    {
        static string Config(string file) => File.ReadAllText(Path.Combine(GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)!, file));
        NeedsConfig needs = NeedsConfig.LoadFromJson(Config("needs.json"));
        CreatureContent creatures = TestCreatures.WithoutWanderers();
        AuthoritativeWorld world = TestWorld.Create(text, d => d with
        {
            Economy = economy,
            Creatures = creatures,
            NeedsConfig = needs,
            FoodCatalog = FoodCatalog.LoadFromJson(Config("food.json"), needs.FoodMax),
            Entropy = TestGameplayEntropy.Create(339UL),
            Time = clock,
        });
        ScriptNotices notices = new(_services);
        world.Shared.Notices.Set(notices);
        ScriptStage stage = new(clock, world.StepFixedTick, answered: _services.Flush);
        ScriptCast cast = new(clock, economy, scene: 6);

        Vector2 spawn = world.DefaultSpawnWorldPosition;
        int x = (int)MathF.Floor(spawn.X / 32f);
        int y = (int)MathF.Floor(spawn.Y / 32f);
        for (int ty = y - 10; ty <= y + 14; ty++)
        {
            for (int tx = x - 14; tx <= x + 14; tx++)
            {
                world.Chunks.LayTile(tx, ty, new MapTile(BiomeKind.LushPlains, 0.5f, 0.5f, 0.5f, false, 0));
            }
        }

        // A kitchen with a stove, and a bed beside it in the open.
        for (int dx = -8; dx <= -4; dx++)
        {
            world.Chunks.Buildings.ForcePlaceStructure(x + dx, y + 4, StructureKind.WoodWall);
            world.Chunks.Buildings.ForcePlaceStructure(x + dx, y + 8, StructureKind.WoodWall);
            for (int dy = 5; dy <= 7; dy++)
            {
                StructureKind kind = dx is -8 or -4 ? StructureKind.WoodWall : StructureKind.WoodFloor;
                world.Chunks.Buildings.ForcePlaceStructure(x + dx, y + dy, kind);
            }
        }

        world.Chunks.Buildings.ForcePlaceStructure(x - 5, y + 6, StructureKind.Stove);
        Vector2 kitchen = ScriptStage.Centre(x - 6, y + 6);
        Vector2 stand = ScriptStage.Centre(x, y);

        CharacterRecord ada = cast.Character(
            "Ada", "overworld", stand, 500L, (0, cast.Item("wood_sword")), (1, cast.Item("cooked_meat", 30)), (2, cast.Item("raw_meat", 8)));
        CharacterRecord ben = cast.Character("Ben", "overworld", stand + new Vector2(32f, 0f), 500L, (0, cast.Item("wood_sword")), (1, cast.Item("cooked_meat", 9)));
        text.Note("enter", world.TryEnterWorld(Ada, ada));
        text.Note("enter", world.TryEnterWorld(Ben, ben));
        stage.Step(2 * TestWorld.TickRate);

        void Hunger(ulong connection, float food, float rest)
        {
            ref NeedsComponent body = ref world.Simulation.Entities.GetComponent<NeedsComponent>(ScriptStage.State(world, connection).Entity);
            body.Food = food;
            body.Rest = rest;
        }

        void Heal(ulong connection)
        {
            Entity entity = ScriptStage.State(world, connection).Entity;
            float max = world.Simulation.Entities.GetHealth(entity).Max;
            world.Simulation.Entities.SetHealth(entity, new HealthComponent(max, max));
        }

        void Body(string label, ulong connection)
        {
            PlayerState state = ScriptStage.State(world, connection);
            text.Note(label, state.EatingSlot, state.RestMode, state.IsDead, world.Simulation.Entities.HasTransform(state.Entity)
                ? world.Simulation.Entities.GetHealth(state.Entity).Current
                : -1f);
        }

        Entity Bite(Vector2 at)
        {
            ScaledMonsterStats stats = new MonsterScaling(creatures.Spawning).Compute(0f, false, creatures.Catalog.GetDefinition(0));
            return MonsterFactory.Spawn(
                world.Simulation, creatures.Catalog,
                new MonsterBirth(0, at, stats, creatures.Spawning.MonsterLayer, creatures.Spawning.TargetLayerMask));
        }

        void Eat(ulong connection, Vector2 at, byte slot)
        {
            ScriptStage.Move(world, connection, at);
            Hunger(connection, 10f, 60f);
            text.Note("select", world.TrySelectHotbarSlot(connection, slot));
            stage.Step(TestWorld.TickRate);
            text.Note("eat", world.EnqueueAttackInput(connection, 0UL, at + new Vector2(10f, 0f), slot));
            stage.Step(1);
            Body("eating", connection);
        }

        // Ends in a kitchen and outside.
        Eat(Ada, kitchen, 1);
        stage.Step(8 * TestWorld.TickRate);
        float fed = world.Simulation.Entities.GetComponent<NeedsComponent>(ScriptStage.State(world, Ada).Entity).Food;
        Body($"ate in the kitchen, food eaten {fed > 10f}", Ada);
        Eat(Ada, stand, 1);
        stage.Step(8 * TestWorld.TickRate);
        Body("ate outside", Ada);

        // The food moves, a blow lands, the connection drops.
        Eat(Ada, stand, 2);
        ScriptStage.State(world, Ada).Inventory.SetSlot(2, cast.Item("wood_sword"));
        stage.Step(8 * TestWorld.TickRate);
        Body("food moved", Ada);
        ScriptStage.State(world, Ada).Inventory.SetSlot(2, cast.Item("raw_meat", 8));

        Eat(Ada, stand, 1);
        Entity biter = Bite(stand + new Vector2(16f, 0f));
        stage.Step(2 * TestWorld.TickRate);
        world.Simulation.DespawnEntity(biter);
        PlayerState bitten = ScriptStage.State(world, Ada);
        HealthComponent health = world.Simulation.Entities.GetHealth(bitten.Entity);
        Body($"bitten, meal stopped {bitten.EatingSlot < 0}, health lost {health.Current < health.Max}", Ada);
        Heal(Ada);
        stage.Step(12 * TestWorld.TickRate);

        // Only a player whom a fight holds lingers: the fight is written on them, so that no blow ends the meal first.
        Eat(Ben, stand + new Vector2(64f, 0f), 1);
        ScriptStage.State(world, Ben).LastCombatDamageTick = world.CurrentTick;
        text.Note("leave", world.LeaveWorld(Ben));
        stage.Step(2);
        text.Note("lingering", world.Players.FindByCharacter(ben.Id) is { IsLingering: true });
        stage.Step(70 * TestWorld.TickRate);
        text.Note("back", world.TryEnterWorld(Ben, world.Newest(ben)));
        stage.Step(TestWorld.TickRate);
        Heal(Ben);

        // A bed breaks under a sleeper.
        world.Chunks.Buildings.ForcePlaceStructure(x + 4, y + 6, StructureKind.WoodBed);
        ScriptStage.Move(world, Ada, ScriptStage.Centre(x + 4, y + 7));
        stage.Step(2);
        text.Note($"rest {world.TrySetResting(Ada, true)}", ScriptStage.State(world, Ada).RestMode);
        stage.Step(2 * TestWorld.TickRate);
        text.Note("bed gone", world.Chunks.Buildings.TryDemolishStructure(x + 4, y + 6));
        stage.Step(2 * TestWorld.TickRate);
        Body("woken", Ada);

        async Task DuelAsync()
        {
            Heal(Ada);
            Heal(Ben);
            ScriptStage.Move(world, Ada, stand);
            ScriptStage.Move(world, Ben, stand + new Vector2(32f, 0f));
            stage.Step(12 * TestWorld.TickRate);
            text.Note("duel Invite", await stage.AnswerAsync(
                world.Duels.SubmitDuelCommandAsync(Ada, DuelAction.Invite, ScriptStage.State(world, Ben).Session.PlayerNetworkId)).ConfigureAwait(false));
            text.Note("duel Accept", await stage.AnswerAsync(
                world.Duels.SubmitDuelCommandAsync(Ben, DuelAction.Accept, ScriptStage.State(world, Ada).Session.PlayerNetworkId)).ConfigureAwait(false));
            stage.Step(5 * TestWorld.TickRate);
            text.Note("dueling", world.IsDueling(Ada), world.IsDueling(Ben));
        }

        async Task AdminAsync(
            WorldAdminActionKind kind, ulong actor, ulong target = 0UL, string s0 = "", float f0 = 0f, float f1 = 0f, long i0 = 0L, long i1 = 0L,
            bool flag = false)
        {
            text.Note($"admin {kind}", await stage.AnswerAsync(
                world.Features.Admin.SubmitAdminActionAsync(new WorldAdminRequest(kind, actor, target, s0, f0, f1, i0, i1, flag))).ConfigureAwait(false));
        }

        // Starving in a duel is losing it; outside, it is dying.
        await DuelAsync().ConfigureAwait(false);
        Hunger(Ben, 0f, 0f);
        Entity hungry = ScriptStage.State(world, Ben).Entity;
        world.Simulation.Entities.SetHealth(hungry, new HealthComponent(0.3f, world.Simulation.Entities.GetHealth(hungry).Max));
        for (int i = 0; i < 60 && world.IsDueling(Ben); i++)
        {
            stage.Step(TestWorld.TickRate);
        }

        Body($"starved in a duel, duel over {!world.IsDueling(Ada) && !world.IsDueling(Ben)}", Ben);
        Hunger(Ben, 100f, 100f);
        Heal(Ben);
        Hunger(Ben, 0f, 0f);
        world.Simulation.Entities.SetHealth(hungry, new HealthComponent(0.3f, world.Simulation.Entities.GetHealth(hungry).Max));
        for (int i = 0; i < 60 && !world.IsPlayerDead(Ben); i++)
        {
            stage.Step(TestWorld.TickRate);
        }

        Body("starved outside", Ben);
        text.Note($"respawn {world.TryRespawn(Ben)}");
        stage.Step(2);
        Hunger(Ben, 100f, 100f);

        // Feeding ends no duel; revoking refuses nobody and ends none either; the others end it first.
        await DuelAsync().ConfigureAwait(false);
        await AdminAsync(WorldAdminActionKind.FeedPlayer, Ada, Ben).ConfigureAwait(false);
        ScriptStage.State(world, Ben).IsGodMode = true;
        await AdminAsync(WorldAdminActionKind.RevokePrivileges, Ada, Ben, i0: 1, i1: 1).ConfigureAwait(false);
        text.Note("still dueling", world.IsDueling(Ben), ScriptStage.State(world, Ben).IsGodMode);
        await AdminAsync(WorldAdminActionKind.ApplyStatusEffect, Ada, Ben, "no_such_effect", 6f).ConfigureAwait(false);
        text.Note("still dueling", world.IsDueling(Ben));
        await AdminAsync(WorldAdminActionKind.KillTarget, Ada, Ben).ConfigureAwait(false);
        Body($"killed in a duel, duel over {!world.IsDueling(Ada) && !world.IsDueling(Ben)}", Ben);
        text.Note("dueling", world.IsDueling(Ada), world.IsDueling(Ben));

        // A dead player takes no effect.
        await AdminAsync(WorldAdminActionKind.ApplyStatusEffect, Ada, Ben, "poisoned", 6f).ConfigureAwait(false);
        await AdminAsync(WorldAdminActionKind.ApplyStatusEffect, Ada, Ada, "no_such_effect", 6f).ConfigureAwait(false);
        await AdminAsync(WorldAdminActionKind.KillTarget, Ada, Ben).ConfigureAwait(false);
        await AdminAsync(WorldAdminActionKind.HealPlayer, Ada, Ben).ConfigureAwait(false);
        await AdminAsync(WorldAdminActionKind.ClearStatusEffects, Ada, 999UL).ConfigureAwait(false);
        await AdminAsync(WorldAdminActionKind.RevokePrivileges, Ada, 999UL, i0: 1).ConfigureAwait(false);
        await AdminAsync(WorldAdminActionKind.SetGameMode, Ada, Ben, i0: 1).ConfigureAwait(false);
        await AdminAsync(WorldAdminActionKind.RevokePrivileges, Ada, Ben, i1: 1).ConfigureAwait(false);

        // Summons with and without a body in the world, and every way to name what is killed.
        string monster = creatures.Catalog.GetDefinition(0).Id;
        ScriptStage.Move(world, Ada, stand);
        stage.Step(2);
        await AdminAsync(WorldAdminActionKind.SummonCreature, Ada, s0: monster, i0: 3).ConfigureAwait(false);
        await AdminAsync(WorldAdminActionKind.SummonCreature, Ada, s0: monster.ToUpperInvariant(), f0: 2f, f1: -2f, i0: 1, i1: 7).ConfigureAwait(false);
        await AdminAsync(WorldAdminActionKind.SummonCreature, 0UL, s0: monster, i0: 2).ConfigureAwait(false);
        await AdminAsync(WorldAdminActionKind.SummonCreature, 999UL, s0: monster, f0: x + 3, f1: y + 3, i0: 25, i1: 1).ConfigureAwait(false);
        await AdminAsync(WorldAdminActionKind.SummonCreature, Ada, s0: "no_such_monster").ConfigureAwait(false);
        await AdminAsync(WorldAdminActionKind.SummonCreature, Ada, s0: monster, f0: 1e9f, f1: 0f, i1: 1).ConfigureAwait(false);
        await AdminAsync(WorldAdminActionKind.KillTarget, Ada, s0: "@e[limit=2]").ConfigureAwait(false);
        await AdminAsync(WorldAdminActionKind.KillTarget, 0UL, s0: "@e[type=monster,limit=1]").ConfigureAwait(false);
        await AdminAsync(WorldAdminActionKind.KillTarget, 999UL, s0: "@e").ConfigureAwait(false);
        await AdminAsync(WorldAdminActionKind.KillTarget, Ada, s0: "monsters").ConfigureAwait(false);
        await AdminAsync(WorldAdminActionKind.KillTarget, Ada, s0: "@a[name=Ben]").ConfigureAwait(false);
        await AdminAsync(WorldAdminActionKind.KillTarget, Ada, s0: "@s[name=Ben]").ConfigureAwait(false);
        await AdminAsync(WorldAdminActionKind.KillTarget, 0UL, s0: "@s").ConfigureAwait(false);
        await AdminAsync(WorldAdminActionKind.KillTarget, Ada, s0: "@s").ConfigureAwait(false);
        await AdminAsync(WorldAdminActionKind.KillTarget, Ada, s0: "@s").ConfigureAwait(false);
        await AdminAsync(WorldAdminActionKind.HealPlayer, Ada, Ada).ConfigureAwait(false);
        await AdminAsync(WorldAdminActionKind.KillTarget, Ada, s0: "@r[limit=1,name=Ada]").ConfigureAwait(false);
        await AdminAsync(WorldAdminActionKind.KillTarget, Ada, s0: "@p[bad").ConfigureAwait(false);
        await AdminAsync(WorldAdminActionKind.QueryPosition, 0UL).ConfigureAwait(false);
        await AdminAsync(WorldAdminActionKind.LocatePoi, 0UL, s0: "village").ConfigureAwait(false);
        await AdminAsync((WorldAdminActionKind)250, Ada).ConfigureAwait(false);
        stage.Step(2 * TestWorld.TickRate);
        text.Note("leave", world.LeaveWorld(Ada));
        text.Note("leave", world.LeaveWorld(Ben));
        stage.Step(2);

        foreach (string mark in (string[])
            [
                "ate in the kitchen, food eaten True", "bitten, meal stopped True, health lost True", "lingering True", "bed gone True",
                "starved in a duel, duel over True", "killed in a duel, duel over True",
            ])
        {
            marks.Add(mark);
        }
    }
}
