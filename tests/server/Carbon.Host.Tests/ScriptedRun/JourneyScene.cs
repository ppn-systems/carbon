// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.World;
using Carbon.Application.World;
using Carbon.Application.World.Players;
using Carbon.Economy;
using Carbon.Maps.Biomes;
using Carbon.Maps.Caverns;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Hydrology;
using Carbon.Testing;

namespace Carbon.Host.Tests.ScriptedRun;

/// <summary>
/// One traveller on the move: on horseback, across a lake by boat, up to town by balloon and back, and down into a cave
/// and out again.
/// </summary>
internal sealed class JourneyScene(TranscriptSink text, ManualClock clock, GameEconomy economy)
{
    private const ulong Rider = 3001UL;

    private readonly ScriptCast _cast = new(clock, economy, scene: 3);
    private readonly ServiceTranscriptSink _services = new(text);

    public async Task PlayAsync(ICollection<string> marks)
    {
        WorldDirectory directory = TestWorld.CreateDirectory(text, d => d with
        {
            RiftStore = TestWorld.EphemeralDatabase.Rift,
            Economy = economy,
            Entropy = TestGameplayEntropy.Create(163UL),
            Time = clock,
        });
        await directory.InitializeAllFromStoreAsync().ConfigureAwait(false);
        directory.Shared.Notices.Set(new ScriptNotices(_services));
        ScriptStage stage = new(clock, directory.StepFixedTick, answered: _services.Flush);
        _ = directory.TryGetWorld("overworld", out AuthoritativeWorld? found);
        AuthoritativeWorld wild = found!;
        int x = (int)MathF.Floor(wild.DefaultSpawnWorldPosition.X / 32f);
        int y = (int)MathF.Floor(wild.DefaultSpawnWorldPosition.Y / 32f);

        (int balloonX, int balloonY) = OverworldBalloon.Of(wild);

        // A long meadow south of the spawn to ride on, and a deep lake north of it to sail.
        for (int ty = y - 14; ty <= y + 60; ty++)
        {
            for (int tx = x - 3; tx <= x + 40; tx++)
            {
                if ((tx, ty) != (balloonX, balloonY))
                {
                    wild.Chunks.LayTile(tx, ty, ty < y - 4
                        ? new MapTile(BiomeKind.ShallowWater, WaterDepth.ToElevation(0.16f), 0.5f, 0.5f, false, 0)
                        : new MapTile(BiomeKind.LushPlains, 0.5f, 0.5f, 0.5f, false, 0));
                }
            }
        }

        CharacterRecord rider = _cast.Character(
            "Rider", "overworld", ScriptStage.Centre(x, y), 0L, (0, _cast.Item("brown_horse")), (1, _cast.Item("wood_boat")));
        text.Note("enter", directory.TryEnterWorld(Rider, rider));
        stage.Step(2 * TestWorld.TickRate);

        text.Note("select", wild.TrySelectHotbarSlot(Rider, 0));
        this.Walk(wild, stage, new Vector2(0f, 1f), 8 * TestWorld.TickRate, sprint: true);
        text.Note($"rode {ScriptStage.State(wild, Rider).MountMovingSeconds > 0f}");

        ScriptStage.Move(wild, Rider, ScriptStage.Centre(x + 5, y - 9));
        text.Note("select", wild.TrySelectHotbarSlot(Rider, 1));
        this.Walk(wild, stage, new Vector2(1f, 0f), 6 * TestWorld.TickRate, sprint: false);
        text.Note($"sailed {ScriptStage.State(wild, Rider).BoatMovingSeconds > 0f}");

        // The balloon beside the spawn goes up to town, and the town's airship comes down again.
        await this.TravelAsync(directory, stage, "skyhaven", balloonX, balloonY, beside: 1).ConfigureAwait(false);
        await this.TravelAsync(directory, stage, "overworld", 0, 41, beside: 1).ConfigureAwait(false);

        CaveEntranceSite cave = FindCave();
        await this.TravelAsync(directory, stage, "caverns", cave.TileX, cave.TileY, beside: 0).ConfigureAwait(false);
        await this.TravelAsync(directory, stage, "overworld", cave.TileX, cave.TileY, beside: 0).ConfigureAwait(false);

        text.Note("leave", directory.LeaveWorld(Rider));
        stage.Step(2);
        await directory.FlushDirtyPersistenceAsync().ConfigureAwait(false);

        foreach (string mark in (string[])
            [
                "rode True", "sailed True", "travel overworld->skyhaven Ok", "travel skyhaven->overworld Ok",
                "travel overworld->caverns Ok", "travel caverns->overworld Ok",
            ])
        {
            marks.Add(mark);
        }
    }

    private static CaveEntranceSite FindCave()
    {
        CaveEntranceResolver caves = new ProceduralWorldGenerator(1337UL).Caves;
        for (int cy = -5; cy <= 5; cy++)
        {
            for (int cx = -5; cx <= 5; cx++)
            {
                if (caves.GetCell(cx, cy) is { Exists: true } site)
                {
                    return site;
                }
            }
        }

        throw new InvalidOperationException("No cave near the origin.");
    }

    private void Walk(AuthoritativeWorld world, ScriptStage stage, Vector2 direction, int ticks, bool sprint)
    {
        for (int i = 0; i < ticks; i++)
        {
            PlayerState state = ScriptStage.State(world, Rider);
            world.EnqueueMoveInput(Rider, state.LastClientTick + 1U, direction, sprint);
            stage.Step(1);
        }
    }

    // Stands the traveller at the portal (on a cave mouth, north of a balloon) and asks for the journey, as the client does.
    private async Task TravelAsync(WorldDirectory directory, ScriptStage stage, string to, int tileX, int tileY, int beside)
    {
        ScriptStage.Move(directory.ResolveForConnection(Rider), Rider, ScriptStage.Centre(tileX, tileY - beside));
        stage.Step(2);
        string from = directory.ResolveForConnection(Rider).WorldId;
        WorldTransferOutcome outcome = await directory.SubmitPortalInteractAsync(Rider, to, tileX, tileY).ConfigureAwait(false);
        _services.Flush();
        if (outcome.Told)
        {
            stage.Step(JourneySteps.LongestTicks);
        }

        text.Note($"travel {from}->{to} {outcome.Status}", outcome);
        text.Note($"now in {directory.ResolveForConnection(Rider).WorldId}");
        stage.Step(TestWorld.TickRate);
    }
}
