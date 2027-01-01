// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.App.Abstractions.Configuration.Launch;
using Carbon.App.Abstractions.World.Combat;
using Carbon.App.Abstractions.World.Views;
using Carbon.App.Audio;
using Carbon.App.Audio.Playback;
using Carbon.App.Hud.Elements;
using Carbon.App.Networking.Configuration;
using Carbon.App.Networking.Core;
using Carbon.App.Networking.Session;
using Carbon.Contracts.Common.Worlds;
using Carbon.Contracts.Entities.Attacks;
using Carbon.Contracts.Entities.Presence;
using Carbon.App.Gameplay.Audio;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.Audio;
using Carbon.Graphics.Audio.Catalog;
using Carbon.Graphics.Audio.Decoding;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The probe and the director of one crowded frame, together, while cues start.</summary>
public sealed class WorldSoundFrameAllocationTests
{
    private const int Monsters = 100;
    private const int Players = 20;
    private const int Arrows = 40;
    private const int Passing = 10;

    [Fact]
    public async Task ProbeAndDirector_ACrowdWithArrowsComingAndGoing_AllocatesNothing()
    {
        string root = Path.Combine(RepositoryPaths.Root, "resources", "audio");
        string cacheDir = Path.Combine(Path.GetTempPath(), $"carbon-sound-frame-{Guid.NewGuid():N}");
        try
        {
            MultiplayerSession session = new(new ServerOptions(), new PathOptions(TestMachine.NewPlayerFolder(), TestMachine.FindModsFolder) { ConfigCacheDirectory = cacheDir });
            await using (session.ConfigureAwait(true))
            {
                session.Feature<GameConfigSession>().Apply(SyncedStructureCatalogTests.Catalog(1, SyncedStructureCatalogTests.ShippedJson()));
                session.Parts.Scene.Inbox.ApplyZoneTransfer(WorldInboxEvent.ForZoneTransfer(
                    playerNetworkId: 9UL,
                    worldId: "skyhaven",
                    worldKind: WorldKind.TownHub,
                    generatorKind: "skyhaven",
                    worldSeed: 50501UL,
                    frequency: 0.02f,
                    position: Vector2.Zero));
#pragma warning disable CA2000 // GameAudio owns the engine, which disposes the backend.
                CountingAudioBackend backend = new();
                using GameAudio audio = GameAudio.FromEngine(new AudioEngine(
                    backend, AudioCatalog.Parse(await File.ReadAllTextAsync(Path.Combine(root, "audio.json"))), new OggAssetSource(root)));
#pragma warning restore CA2000
                audio.Engine.LoadClips();
                WorldSoundDirector director = new(audio);
                WorldSoundProbe probe = new(session);
                HudUiState hud = new();
                RemoteEntityView[][] crowds = [Crowd(striking: false, firstArrow: 0), Crowd(striking: true, firstArrow: Passing)];

                AllocationResult window = AllocationProbe.Measure(400, warmupIterations: 400, i =>
                {
                    WorldSoundFrame frame = probe.Read(hud, Vector2.Zero, night: false, rain: 0f);
                    // The session has no link here, and nobody is heard while the link is down.
                    frame.Around = frame.Around with { Severed = false };
                    director.Update(in frame, crowds[i / 30 % 2], 0.05f);
                    audio.Update(0.05f);
                });
                int before = backend.VoicesStarted;
                director.Update(probe.Read(hud, Vector2.Zero, night: false, rain: 0f), [], 0.05f);

                before.Should().BeGreaterThan(100, "cues start while the frames are counted");
                window.Bytes.Should().Be(0, $"the sound of the world is read and played every frame ({window})");
            }
        }
        finally
        {
            if (Directory.Exists(cacheDir))
            {
                Directory.Delete(cacheDir, recursive: true);
            }
        }
    }

    private static RemoteEntityView[] Crowd(bool striking, int firstArrow)
    {
        RemoteEntityView[] crowd = new RemoteEntityView[Monsters + Players + Arrows];
        AttackPhaseView attack = striking ? new AttackPhaseView(default, AttackPhase.Windup, 0.5f, default, default, 0f, 0f, default) : default;
        for (int i = 0; i < Monsters; i++)
        {
            crowd[i] = new(
                1000UL + (ulong)i, EntityKind.Monster, "slime", new Vector2(i * 4f, 0f), Vector2.Zero, 8f, 30f, 100f,
                ArchetypeId: 101, Attack: attack);
        }

        for (int i = 0; i < Players; i++)
        {
            crowd[Monsters + i] = new(2000UL + (ulong)i, EntityKind.Player, "other", new Vector2(i * 8f, 40f), Vector2.Zero, 8f, 100f, 100f);
        }

        for (int i = 0; i < Arrows; i++)
        {
            crowd[Monsters + Players + i] = new(
                3000UL + (ulong)(firstArrow + i), EntityKind.Projectile, "arrow", new Vector2(i * 6f, 80f), Vector2.Zero, 2f, 1f, 1f);
        }

        return crowd;
    }
}
