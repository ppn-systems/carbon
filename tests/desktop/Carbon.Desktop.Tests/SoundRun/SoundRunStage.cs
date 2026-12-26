// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Desktop.Audio;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Hydrology;

namespace Carbon.Desktop.Tests.SoundRun;

/// <summary>
/// The scripted world of the recorded run, handed to director and engine frame by frame. The script says what the world
/// is; only <see cref="Compose"/> knows what the director is handed.
/// </summary>
internal sealed class SoundRunStage
{
    public const float Frame = 0.05f;
    public const float TileSize = 32f;

    private readonly SoundRunOutput _output = SoundRunOutput.Create();
    private string? _music;
    private string? _ambience;

    public SoundRunStage() => this.Director = new WorldSoundDirector(_output.Audio);

    public WorldSoundDirector Director { get; }

    public Vector2 Position;
    public bool Moving;
    public bool Sprinting;
    public float JumpHeight;
    public SwimState Swim;
    public bool Aboard;
    public BiomeKind Biome = BiomeKind.LushPlains;
    public StructureKind Floor = StructureKind.None;
    public bool Night;
    public float Rain;
    public WorldKind WorldKind = WorldKind.Overworld;
    public string WorldId = "overworld";
    public ActionState Action = ActionState.None;
    public ConsumedSound Consumed;
    public bool Dead;
    public int Level = 1;
    public long Gold = 100;
    public long Diamonds = 1;
    public int Bag = 3;
    public float Health = 100f;
    public float MaxHealth = 100f;
    public bool WindowOpen;
    public bool TraderOpen;
    public uint Windows;
    public uint Pings;
    public uint Enchants;
    public bool Enchanted;
    public uint Repairs;
    public bool Repaired;
    public Vector2? Furnace;
    public Vector2? Campfire;
    public DoorMove[] Doors = [];
    public FishingView Fishing;
    public Vector2 Float;
    public uint Strikes;
    public Vector2 StrikeAt;
    public ActorVisualEffectMask Effects;
    public List<RemoteEntityView> Remotes { get; } = [];

    public override string ToString() => _output.ToString();

    public void Note(string label) => _output.Write("## " + label);

    public void Step()
    {
        WorldSoundFrame frame = this.Compose();
        this.Director.Update(in frame, this.Remotes, Frame);
        _output.Audio.Update(Frame);
        _output.Pass(Frame);
        this.Doors = [];
        this.WriteBeds();
    }

    public void Run(float seconds)
    {
        for (int i = 0; i < (int)MathF.Round(seconds / Frame); i++)
        {
            this.Step();
        }
    }

    /// <summary>Moves the hero this fast for so long, a frame at a time.</summary>
    public void Walk(float seconds, float unitsPerSecond)
    {
        this.Moving = true;
        for (int i = 0; i < (int)MathF.Round(seconds / Frame); i++)
        {
            this.Position.X += unitsPerSecond * Frame;
            this.Step();
        }

        this.Moving = false;
        this.Step();
    }

    private void WriteBeds()
    {
        if (this.Director.DesiredMusic != _music)
        {
            _music = this.Director.DesiredMusic;
            _output.Write("  music " + (_music ?? "none"));
        }

        if (this.Director.DesiredAmbience != _ambience)
        {
            _ambience = this.Director.DesiredAmbience;
            _output.Write("  ambience " + (_ambience ?? "none"));
        }
    }

    private WorldSoundFrame Compose() => new()
    {
        Listener = this.Position,
        PlayerPosition = this.Position,
        TileSize = TileSize,
        Health = this.Health,
        MaxHealth = this.MaxHealth,
        Moving = this.Moving,
        Sprinting = this.Sprinting,
        JumpHeight = this.JumpHeight,
        Swim = this.Swim,
        Biome = this.Biome,
        Floor = this.Floor,
        Night = this.Night,
        Rain = this.Rain,
        WorldKind = this.WorldKind,
        WorldId = this.WorldId,
        Action = this.Action,
        Consumed = this.Consumed,
        Dead = this.Dead,
        Level = this.Level,
        Gold = this.Gold,
        Diamonds = this.Diamonds,
        BagItemCount = this.Bag,
        WindowOpen = this.WindowOpen,
        TraderOpen = this.TraderOpen,
        WindowSerial = this.Windows,
        PingSerial = this.Pings,
        EnchantSerial = this.Enchants,
        EnchantSucceeded = this.Enchanted,
        RepairSerial = this.Repairs,
        RepairSucceeded = this.Repaired,
        HasLitFurnace = this.Furnace is not null,
        FurnacePosition = this.Furnace ?? default,
        HasCampfire = this.Campfire is not null,
        CampfirePosition = this.Campfire ?? default,
        DoorsMoved = this.Doors,
        Fishing = this.Fishing,
        FloatPosition = this.Float,
        FloatLandsAfter = 0.3f,
        FishBreaksAfter = 0.2f,
        LandedStrikes = this.Strikes,
        StrikePosition = this.StrikeAt,
        LocalVisualEffects = this.Effects,
    };
}
