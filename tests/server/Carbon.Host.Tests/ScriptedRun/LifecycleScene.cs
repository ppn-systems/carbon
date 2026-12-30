// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.World;
using Carbon.Application.World;
using Carbon.Contracts.Maps.Building;
using Carbon.Creatures;
using Carbon.Creatures.Scaling;
using Carbon.Creatures.Spawning;
using Carbon.Host.Configuration;
using Carbon.Host.Lifecycle;
using Carbon.Infrastructure.Config;
using Carbon.Maps.Biomes;
using Carbon.Maps.Data;
using Carbon.Testing;
using Microsoft.Extensions.Logging.Abstractions;

namespace Carbon.Host.Tests.ScriptedRun;

/// <summary>
/// What happens around the play: a connection lost in a fight, every swappable table reloaded, a save the store refuses
/// and a shutdown with requests still waiting.
/// </summary>
internal sealed class LifecycleScene(TranscriptSink text, ManualClock clock)
{
    private const ulong Stayer = 4001UL;
    private const ulong Faller = 4002UL;
    private const ulong Returned = 4003UL;

    private readonly ServiceTranscriptSink _services = new(text);

    public async Task PlayAsync(ICollection<string> marks)
    {
        using ScriptConfig folder = new();
        GameConfigStore config = GameConfigStore.Load(folder.Folder);
        ServerGameConfig data = ServerGameConfig.Load(config.Catalog);
        ScriptCast cast = new(clock, data.Economy, scene: 4);
        ScriptCharacterStore characters = new(text);
        CreatureContent creatures = TestCreatures.WithoutWanderers();
        WorldDirectory directory = TestWorld.CreateDirectory(text, d => d with
        {
            RiftStore = new InMemoryRiftStore(),
            CharacterStore = characters.Store,
            WorldRows = new InMemoryWorldRowsStore(characters: characters.Store),
            Economy = data.Economy,
            NeedsConfig = data.Needs,
            FoodCatalog = data.Food,
            Progression = data.Progression,
            Creatures = creatures,
            Entropy = TestGameplayEntropy.Create(164UL),
            Time = clock,
        });
        ServerGameConfig.BindHotReload(config, directory);
        await directory.InitializeAllFromStoreAsync().ConfigureAwait(false);
        directory.Shared.Notices.Set(new ScriptNotices(_services));
        ScriptStage stage = new(clock, directory.StepFixedTick, answered: _services.Flush);
        _ = directory.TryGetWorld("overworld", out AuthoritativeWorld? found);
        AuthoritativeWorld wild = found!;
        Vector2 stand = wild.DefaultSpawnWorldPosition + new Vector2(60f * 32f, 0f);
        int x = (int)MathF.Floor(stand.X / 32f);
        int y = (int)MathF.Floor(stand.Y / 32f);
        for (int ty = y - 6; ty <= y + 6; ty++)
        {
            for (int tx = x - 8; tx <= x + 8; tx++)
            {
                wild.Chunks.LayTile(tx, ty, new MapTile(BiomeKind.LushPlains, 0.5f, 0.5f, 0.5f, false, 0));
            }
        }

        CharacterRecord stayer = cast.Character("Stayer", "overworld", stand, 500L, (0, cast.Item("wood_sword")));
        CharacterRecord faller = cast.Character("Faller", "overworld", stand + new Vector2(0f, 96f), 500L);
        text.Note("enter", directory.TryEnterWorld(Stayer, stayer));
        text.Note("enter", directory.TryEnterWorld(Faller, faller));
        stage.Step(4 * TestWorld.TickRate);

        this.LoseConnection(directory, wild, creatures, stage, faller);
        this.Reload(folder, config, stage);
        await this.SaveAsync(directory, wild, characters, stage).ConfigureAwait(false);
        await this.ShutDownAsync(directory, wild, characters, stage, x, y).ConfigureAwait(false);

        foreach (string mark in (string[])
            [
                "lingering True", "resumed Ok", "gone True", "reloaded food,items,needs,progression,props,races,skills,stamina,status_effects,water",
                "save failed", "save retried", "store refused", "waiting trader", "waiting furnace", "shutting down UnsavedWorldRows{Characters=1;", "stopped Stopped",
            ])
        {
            marks.Add(mark);
        }
    }

    // Faller is hit, then the connection drops: the body stays in the fight and is taken over again. The second time
    // nobody comes back, and it leaves when its time is over.
    private void LoseConnection(
        WorldDirectory directory, AuthoritativeWorld wild, CreatureContent creatures, ScriptStage stage, CharacterRecord faller)
    {
        ScaledMonsterStats stats = new MonsterScaling(creatures.Spawning).Compute(0f, false, creatures.Catalog.GetDefinition(0));
        _ = MonsterFactory.Spawn(wild.Simulation, creatures.Catalog,
            new MonsterBirth(
                0, ScriptStage.Position(wild, Faller) + new Vector2(16f, 0f), stats, creatures.Spawning.MonsterLayer,
                creatures.Spawning.TargetLayerMask));
        stage.Step(3 * TestWorld.TickRate);
        text.Note("leave", directory.LeaveWorld(Faller));
        _services.Flush();
        text.Note($"lingering {wild.Players.FindByCharacter(faller.Id) is { IsLingering: true }}");
        stage.Step(TestWorld.TickRate);
        EnterWorldOutcome back = directory.TryEnterWorld(Returned, faller);
        text.Note($"resumed {back.Status}", back);
        _services.Flush();
        stage.Step(2 * TestWorld.TickRate);
        text.Note("leave", directory.LeaveWorld(Returned));
        _services.Flush();
        stage.Step(60 * TestWorld.TickRate);
        text.Note($"gone {wild.Players.FindByCharacter(faller.Id) is null}");
    }

    // Every table a running world swaps, one value each; the players hear of it on the ticks after.
    private void Reload(ScriptConfig folder, GameConfigStore config, ScriptStage stage)
    {
        folder.Edit("items.json", "\"name\": \"Wood Axe\"", "\"name\": \"Reloaded Axe\"");
        folder.Edit("needs.json", "\"foodDecayPerMinute\": 1.6667", "\"foodDecayPerMinute\": 30");
        folder.Edit("food.json", "\"nutrition\": 10", "\"nutrition\": 11");
        folder.Edit("progression.json", "\"nightMultiplier\": 1.35", "\"nightMultiplier\": 1.5");
        folder.Edit("status_effects.json", "\"moveSpeedMultiplier\": 0.6", "\"moveSpeedMultiplier\": 0.5");
        folder.Edit("stamina.json", "\"sprintDrainPerSecond\": 12", "\"sprintDrainPerSecond\": 13");
        folder.Edit("water.json", "\"maxSeconds\": 30", "\"maxSeconds\": 45");
        folder.Edit("props.json", "\"unseenWithinTiles\": 64", "\"unseenWithinTiles\": 80");
        folder.Edit("races.json", "\"race.human\"", "\"race.human_reloaded\"");
        folder.Edit("skills.json", "\"baseManaCost\": 12", "\"baseManaCost\": 13");
        ConfigReloadOutcome outcome = config.Reload().Outcome;
        text.Note($"reloaded {string.Join(',', outcome.Changed.Order(StringComparer.Ordinal))}", config.ManifestVersion);
        stage.Step(2 * TestWorld.TickRate);
    }

    // A flush the store refuses keeps everything dirty, and the next one stores it.
    private async Task SaveAsync(
        WorldDirectory directory, AuthoritativeWorld wild, ScriptCharacterStore characters, ScriptStage stage)
    {
        Walk(wild, stage);
        characters.RefuseNext();
        try
        {
            await directory.FlushDirtyPersistenceAsync().ConfigureAwait(false);
        }
        catch (IOException refused)
        {
            text.Note($"save failed {refused.Message}", directory.CountUnsaved());
        }

        await directory.FlushDirtyPersistenceAsync().ConfigureAwait(false);
        text.Note("save retried", directory.CountUnsaved());
    }

    // Requests queued for a tick that never comes are answered, and the last save is tried again.
    private async Task ShutDownAsync(
        WorldDirectory directory, AuthoritativeWorld wild, ScriptCharacterStore characters, ScriptStage stage, int x, int y)
    {
        Walk(wild, stage);
        wild.Chunks.Buildings.ForcePlaceStructure(x + 1, y, StructureKind.Furnace);
        ValueTask<WorldMutationOutcome> trader = wild.Trade.SubmitTraderOpenAsync(Stayer, 1UL);
        ValueTask<WorldMutationOutcome> furnace = wild.Smelting.SubmitFurnaceOpenAsync(Stayer, x + 1, y, open: true);
        ValueTask<WorldMutationOutcome> respec = wild.SubmitCharacterRespecAsync(Stayer);

        // The player leaves and no tick or flush follows, so the last save has a row to lose.
        text.Note("leave", directory.LeaveWorld(Stayer));
        _services.Flush();
        text.Note("shutting down", directory.CountUnsaved());
        characters.RefuseNext();
        WorldTickRunner runner = new(
            directory, NullLogger<WorldTickRunner>.Instance, static () => { }, flushEveryTicks: null,
            lastSave: new ShutdownSave(directory, NullLogger<WorldTickRunner>.Instance, delay: TimeSpan.FromMilliseconds(1)));
        WorldTickStopReason reason = await runner.RunAsync(new CancellationToken(canceled: true)).ConfigureAwait(false);

        text.Note("waiting trader", await trader.ConfigureAwait(false));
        text.Note("waiting furnace", await furnace.ConfigureAwait(false));
        text.Note("waiting respec", await respec.ConfigureAwait(false));
        _services.Flush();
        text.Note($"stopped {reason}", directory.CountUnsaved());
    }

    // A few steps, so that there is something to save.
    private static void Walk(AuthoritativeWorld wild, ScriptStage stage)
    {
        for (int i = 0; i < TestWorld.TickRate; i++)
        {
            wild.EnqueueMoveInput(Stayer, ScriptStage.State(wild, Stayer).LastClientTick + 1U, new Vector2(1f, 0f), sprint: false);
            stage.Step(1);
        }
    }
}
