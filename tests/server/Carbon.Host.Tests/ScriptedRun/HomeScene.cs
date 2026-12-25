// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Entities;
using Carbon.Abstractions.World.Commerce;
using Carbon.Abstractions.Persistence;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Abstractions.World;
using Carbon.Application.Achievements;
using Carbon.Application.Parties;
using Carbon.Application.World;
using Carbon.Contracts.Items;
using Carbon.Contracts.Social;
using Carbon.Creatures;
using Carbon.Creatures.Scaling;
using Carbon.Creatures.Spawning;
using Carbon.Economy;
using Carbon.Infrastructure.Persistence.InMemory;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Progression.Achievements;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Testing;
using FluentAssertions;

namespace Carbon.Host.Tests.ScriptedRun;

/// <summary>
/// What a player does around home: smelting in a furnace, a contract from the bounty board that fills the codex, and a
/// respec, with a companion in the party and the achievements counting.
/// </summary>
internal sealed class HomeScene(TranscriptSink text, ScriptClock clock, GameEconomy economy)
{
    private const ulong Keeper = 2001UL;
    private const ulong Friend = 2002UL;

    private readonly ScriptCast _cast = new(clock, economy, scene: 2);
    private readonly ServiceTranscriptSink _services = new(text);
    private readonly CreatureContent _creatures = TestCreatures.WithoutWanderers();

    public async Task PlayAsync(ICollection<string> marks)
    {
        ScriptNotices notices = new(_services);
        PartyParts parties = new(new PartyRules(), _services, notices, static _ => "skyhaven", time: clock);
        AchievementBook book = new(AchievementCatalog.Embedded);
        AchievementAnnouncer announcer = new(_services, notices);
        AchievementStorage storage = new(book, announcer, AchievementCatalog.Embedded, new InMemoryAchievementStore());
        AchievementLedger achievements = new(book, storage, announcer, static power => (int)(power / 100UL));
        AuthoritativeWorld world = TestWorld.Create(text, d => d with
        {
            Economy = economy,
            Creatures = _creatures,
            BountyStore = new InMemoryBountyStore(),
            CodexStore = new InMemoryCodexStore(),
            Entropy = TestGameplayEntropy.Create(162UL),
            Time = clock,
        });
        world.Achievements = achievements;
        world.Parties = parties.Roster;
        world.Notices = notices;
        ScriptStage stage = new(clock, world.StepFixedTick, answered: _services.Flush);

        Vector2 spawn = world.DefaultSpawnWorldPosition;
        int x = (int)MathF.Floor(spawn.X / 32f);
        int y = (int)MathF.Floor(spawn.Y / 32f);
        for (int ty = y - 4; ty <= y + 4; ty++)
        {
            for (int tx = x - 5; tx <= x + 5; tx++)
            {
                world.Chunks.SetTileAtWorld(tx, ty, new MapTile(BiomeKind.LushPlains, 0.5f, 0.5f, 0.5f, false, 0));
            }
        }

        Vector2 stand = ScriptStage.Centre(x, y);
        CharacterRecord keeper = _cast.Character(
            "Keeper", "overworld", stand, 100L,
            (0, _cast.Item("wood_sword")), (1, _cast.Item("copper_ore", 2)), (2, _cast.Item("coal", 1)),
            (3, _cast.Item("marrow_cleansing_elixir", 1))) with
        { Power = 25_000UL, Potential = 20_000UL };
        CharacterRecord friend = _cast.Character("Friend", "overworld", stand + new Vector2(0f, 48f), 0L);
        foreach ((ulong connection, CharacterRecord record) in new[] { (Keeper, keeper), (Friend, friend) })
        {
            text.Note("enter", world.TryEnterWorld(connection, record));
            _services.Flush();
            parties.Presence.OnPlayerEntered(connection, record.Id, record.Name, connection);
            _services.Flush();
            achievements.OnPlayerEntered(connection, record.Id, record.Name, ScriptStage.State(world, connection).Session.PlayerNetworkId);
            await storage.FlushAsync().ConfigureAwait(false);
            _services.Flush();
        }

        await world.WaitForCodexHydrationAsync().ConfigureAwait(false);
        await world.BountyCoordinator.WaitForPendingHydrationsAsync().ConfigureAwait(false);
        stage.Step(4);
        parties.Service.Command(Keeper, PartyAction.Invite, "Friend");
        _services.Flush();
        notices.Answer(Friend, accept: true);
        _services.Flush();
        stage.Step(TestWorld.TickRate);

        await this.SmeltAsync(world, stage, x + 2, y).ConfigureAwait(false);
        await this.HuntContractAsync(world, stage, x - 2, y).ConfigureAwait(false);

        text.Note($"allocate {world.TryAllocateCharacterPoint(Keeper, PointAllocationKind.Attribute, (ushort)PrimaryAttributeId.Attack, 4)}");
        stage.Step(2);
        WorldMutationOutcome respec = await stage.AnswerAsync(world.SubmitCharacterRespecAsync(Keeper)).ConfigureAwait(false);
        text.Note($"respec {respec.Status}", respec);
        stage.Step(2);
        achievements.Handle(Keeper, AchievementAction.Refresh, string.Empty);
        _services.Flush();
        stage.Step(2);
        text.Note("leave", world.LeaveWorld(Friend), world.LeaveWorld(Keeper));
        stage.Step(2);
        await storage.FlushAsync().ConfigureAwait(false);
        await world.FlushDirtyPersistenceAsync().ConfigureAwait(false);
        _services.Flush();

        foreach (string mark in (string[])
            [
                "furnace Open Ok", "furnace Ore Ok", "furnace Fuel Ok", "furnace Take Ok", "SendFurnaceStatus", "bounty Accept Ok",
                "bounty Claim Ok", "SendCodexStatus", "SendCodexProgress", "SendPartyStatus", "SendPlayerTitles", "SendAchievementStatus", "allocate Ok", "respec Ok",
            ])
        {
            marks.Add(mark);
        }
    }

    private async Task SmeltAsync(AuthoritativeWorld world, ScriptStage stage, int x, int y)
    {
        world.Chunks.Buildings.ForcePlaceStructure(x, y, StructureKind.Furnace);

        async Task DoAsync(string label, ValueTask<WorldMutationOutcome> pending)
        {
            WorldMutationOutcome outcome = await stage.AnswerAsync(pending).ConfigureAwait(false);
            text.Note($"furnace {label} {outcome.Status}", outcome);
        }

        await DoAsync("Open", world.Smelting.SubmitFurnaceOpenAsync(Keeper, x, y, open: true)).ConfigureAwait(false);
        await DoAsync("Ore", world.Smelting.SubmitFurnaceTransferAsync(
            Keeper, x, y, FurnaceSlot.Input, take: false, 1, 0, (ushort)_cast.Id("copper_ore"))).ConfigureAwait(false);
        await DoAsync("Fuel", world.Smelting.SubmitFurnaceTransferAsync(
            Keeper, x, y, FurnaceSlot.Fuel, take: false, 2, 0, (ushort)_cast.Id("coal"))).ConfigureAwait(false);
        stage.Step(11 * TestWorld.TickRate); // two ores, five seconds each
        await DoAsync("Take", world.Smelting.SubmitFurnaceTransferAsync(
            Keeper, x, y, FurnaceSlot.Output, take: true, 0, 0, (ushort)_cast.Id("copper_ingot"))).ConfigureAwait(false);
        await DoAsync("Close", world.Smelting.SubmitFurnaceOpenAsync(Keeper, x, y, open: false)).ConfigureAwait(false);
    }

    // The board offers contracts in an order of the day; the first one that asks for kills is taken, hunted and claimed.
    private async Task HuntContractAsync(AuthoritativeWorld world, ScriptStage stage, int x, int y)
    {
        world.Chunks.Buildings.ForcePlaceStructure(x, y, StructureKind.BountyBoard);

        async Task<WorldBountyOutcome> ActAsync(BountyActionKind action, byte slot)
        {
            WorldBountyOutcome outcome =
                await stage.AnswerAsync(world.Bounties.SubmitBountyActionAsync(Keeper, action, slot, x, y)).ConfigureAwait(false);
            text.Note($"bounty {action} {outcome.Status}", outcome);
            return outcome;
        }

        WorldBountyOutcome board = await ActAsync(BountyActionKind.Query, 0).ConfigureAwait(false);
        byte contract = (byte)Enumerable.Range(0, board.Entries.Length).First(i => board.Entries[i].ObjectiveKind != BountyObjectiveKind.DeliverMaterial);
        BountyContractEntry entry = (await ActAsync(BountyActionKind.Accept, contract).ConfigureAwait(false)).Entries[contract];
        MonsterScaling scaling = new(_creatures.Spawning);
        ushort kind = 0;
        while (_creatures.Catalog.GetDefinition(kind).ArchetypeId != entry.TargetId)
        {
            kind++;
        }

        for (int i = 0; i < entry.RequiredCount; i++)
        {
            ScaledMonsterStats stats = scaling.Compute(0f, false, _creatures.Catalog.GetDefinition(kind));
            Entity monster = MonsterFactory.Spawn(world.Simulation, _creatures.Catalog,
                new MonsterBirth(
                    kind, ScriptStage.Position(world, Keeper) + new Vector2(24f, 0f), stats, _creatures.Spawning.MonsterLayer,
                    _creatures.Spawning.TargetLayerMask));
            stage.Step(1);
            this.Strike(world, stage, monster);
            stage.Step(10);
        }

        stage.Step(TestWorld.TickRate);
        _ = await ActAsync(BountyActionKind.Claim, contract).ConfigureAwait(false);
    }

    // A real swing at a monster left one hit from death, so the kill takes the path every kill takes.
    private void Strike(AuthoritativeWorld world, ScriptStage stage, Entity monster)
    {
        Entity hero = ScriptStage.State(world, Keeper).Entity;
        for (int i = 0; i < 90 && world.Simulation.Entities.IsAlive(monster); i++)
        {
            Vector2 at = ScriptStage.Position(world, Keeper) + new Vector2(24f, 0f);
            world.Simulation.Entities.SetTransform(monster, world.Simulation.Entities.GetTransform(monster) with { Position = at });
            world.Simulation.Entities.SetHealth(monster, new HealthComponent(0.5f, world.Simulation.Entities.GetHealth(monster).Max));
            float full = world.Simulation.Entities.GetHealth(hero).Max;
            world.Simulation.Entities.SetHealth(hero, new HealthComponent(full, full));
            text.Note("swing", world.EnqueueAttackInput(Keeper, 0UL, at, 0));
            stage.Step(1);
        }

        world.Simulation.Entities.IsAlive(monster).Should().BeFalse("the monster must die");
    }
}
