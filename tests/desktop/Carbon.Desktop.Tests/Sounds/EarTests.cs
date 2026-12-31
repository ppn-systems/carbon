// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using Carbon.Contracts.Entities.Presence;
using Carbon.Desktop.Abstractions.World.Activities;
using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Audio;
using Carbon.Desktop.Audio.Playback;
using Carbon.Desktop.Audio.Tracking;
using Carbon.Desktop.Gameplay.Audio;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.Audio;
using Carbon.Graphics.Audio.Catalog;
using Carbon.Graphics.Audio.Decoding;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using Carbon.Testing;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests.Sounds;

/// <summary>The probe and the director together: what the picture's settings change and what a crowd costs (prompt 337 D8, D10).</summary>
public sealed class EarTests
{
    private const float Frame = 0.05f;

    [Fact]
    public void No_setting_of_the_picture_changes_a_sound()
    {
        // Reduce Motion is the one setting the ear is told of; Reduce Flashes and Low never reach it.
        List<string> moving = Heard(still: false);
        List<string> still = Heard(still: true);

        moving.Should().Contain(name => name.StartsWith("farm_till_", StringComparison.Ordinal))
            .And.Contain(name => name.StartsWith("step_", StringComparison.Ordinal));
        still.Select(Family).Should().Equal(moving.Select(Family));
    }

    [Fact]
    public void The_ear_allocates_nothing_in_a_crowd()
    {
        using CrowdedWorld crowd = new();
        string root = Path.Combine(RepositoryPaths.Root, "resources", "audio");
#pragma warning disable CA2000 // GameAudio owns the engine, which disposes the backend.
        CountingAudioBackend backend = new();
        using GameAudio audio = GameAudio.FromEngine(new AudioEngine(
            backend, AudioCatalog.Parse(File.ReadAllText(Path.Combine(root, "audio.json"))), new OggAssetSource(root)));
#pragma warning restore CA2000
        audio.Engine.LoadClips();
        WorldSoundDirector director = new(audio);
        WorldSoundProbe probe = new();
#pragma warning disable CA2000 // It holds no unmanaged state in a test.
        HudUiState hud = new();
#pragma warning restore CA2000
        Passer[] walking = new Passer[NearestPassers.Capacity];
        FireworkView[] sky = new FireworkView[24];
        uint lit = 0;
        int passers = 0;
        Vector2 boat = Vector2.Zero;

        AllocationResult window = AllocationProbe.Measure(400, warmupIterations: 400, i =>
        {
            _ = crowd.Frame();
            WorldSoundFrame frame = probe.Read(crowd.Session, hud, Vector2.Zero, night: false, rain: 0f, dt: Frame);
            passers = frame.Passers.Length;
            for (int k = 0; k < passers; k++)
            {
                walking[k] = frame.Passers.Span[k] with { Position = frame.Passers.Span[k].Position + new Vector2(i % 200 * 4f, 0f) };
            }

            sky[i % sky.Length] = new FireworkView(new Vector2(i % 24 * 20f, 0f), default, 0f, ++lit);
            boat.X += 9f;
            // The session has no link here, and nobody is heard while the link is down.
            frame.Around = frame.Around with { Severed = false };
            frame.Stance = frame.Stance with { Aboard = true, Position = boat };
            frame.Passers = walking.AsMemory(0, passers);
            frame.Fireworks = sky;
            director.Update(in frame, crowd.Session.RemoteEntities, Frame);
            audio.Update(Frame);
        });

        passers.Should().Be(NearestPassers.Capacity);
        backend.VoicesStarted.Should().BeGreaterThan(100, "cues start while the frames are counted");
        window.Bytes.Should().Be(0, $"the sound of the world is read and played every frame ({window})");
    }

    // The same minute of a field: the hero hoes, another walks past.
    private static List<string> Heard(bool still)
    {
#pragma warning disable CA2000 // Neither holds unmanaged state in a test.
        NamedAudio sound = NamedAudio.Create();
        SubstituteWorldSession session = new();
        session.Inner.ChunkWorld.Returns(new ChunkWorld2D(new ProceduralWorldGenerator(1337UL)));
        List<RemoteEntityView> remotes = [];
        session.Inner.RemoteEntities.Returns(remotes);
        WorldSoundDirector director = new(sound.Audio);
        WorldSoundProbe probe = new();
        HudUiState hud = new();
#pragma warning restore CA2000
        for (int i = 0; i < 40; i++)
        {
            float remaining = MathF.Max(0f, 1f - (i * Frame));
            session.Inner.Pose.Action.Returns(new ActionState(ActionAnimationKind.Till, 1f, remaining, Vector2.UnitX, EquippedItemId: 0, ComboStep: 0));
            remotes.Clear();
            remotes.Add(new RemoteEntityView(9, EntityKind.Player, "other", new Vector2(i * 6f, 40f), Vector2.Zero, 8f, 100f, 100f));
            WorldSoundFrame frame = probe.Read(session, hud, Vector2.Zero, night: false, rain: 0f, still, Frame);
            frame.Around = frame.Around with { Severed = false };
            director.Update(in frame, remotes, Frame);
            sound.Audio.Update(Frame);
        }

        return sound.Started;
    }

    // A cue picks one of its takes at random.
    private static string Family(string file) => file[..file.LastIndexOf('_')];
}
