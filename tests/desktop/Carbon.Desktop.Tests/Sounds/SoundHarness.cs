// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Common.Worlds;
using Carbon.Contracts.Entities.Presence;
using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Audio;
using Carbon.Desktop.Audio.Environment;
using Carbon.Desktop.Audio.Tracking;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Maps.Biomes;

namespace Carbon.Desktop.Tests.Sounds;

/// <summary>A director over the shipped catalog, stepped through a meadow frame by frame.</summary>
internal sealed class SoundHarness
{
    public const float Frame = 0.05f;

    public SoundHarness() => this.Director = new WorldSoundDirector(this.Sound.Audio);

    public NamedAudio Sound { get; } = NamedAudio.Create();

    public WorldSoundDirector Director { get; }

    /// <summary>The frame handed to the director by the next step; change it between steps.</summary>
    public WorldSoundFrame World = Meadow();

    public List<RemoteEntityView> Remotes { get; } = [];

    public void Step(float dt = Frame)
    {
        this.Director.Update(this.World, this.Remotes, dt);
        this.Sound.Audio.Update(dt);
    }

    public void Run(float seconds)
    {
        for (float passed = 0f; passed < seconds - (Frame / 2f); passed += Frame)
        {
            this.Step();
        }
    }

    public static WorldSoundFrame Meadow() => new()
    {
        Stance = new HeroStance { Biome = BiomeKind.LushPlains, Action = ActionState.None },
        Health = new HeroHealth(100f, 100f, Dead: false),
        Around = new Surroundings { WorldKind = WorldKind.Overworld, WorldId = "overworld", TileSize = 32f },
    };

    public static RemoteEntityView Player(ulong id, float x = 64f) =>
        new(id, EntityKind.Player, "other", new Vector2(x, 0f), Vector2.Zero, 8f, 100f, 100f);
}
