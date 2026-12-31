// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Common.Worlds;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Maps.Building;
using Carbon.Desktop.Abstractions.World.Activities;
using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Audio;
using Carbon.Desktop.Audio.Environment;
using Carbon.Desktop.Audio.Tracking;
using Carbon.Maps.Biomes;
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
    public bool Severed;
    public ushort Mount;
    public int CraftsDone;
    public int FurnaceOutput;
    public List<(Vector2 Position, byte Kind, float Age, uint Number)> Fireworks { get; } = [];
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
        for (int i = 0; i < this.Fireworks.Count; i++)
        {
            this.Fireworks[i] = this.Fireworks[i] with { Age = this.Fireworks[i].Age + Frame };
        }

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

    private FireworkView[] Sky()
    {
        FireworkView[] sky = new FireworkView[this.Fireworks.Count];
        for (int i = 0; i < sky.Length; i++)
        {
            (Vector2 position, byte kind, float age, uint number) = this.Fireworks[i];
            sky[i] = new FireworkView(position, kind, age, number);
        }

        return sky;
    }

    private Passer[] Around()
    {
        NearestPassers nearest = new();
        nearest.Clear(this.Position);
        for (int i = 0; i < this.Remotes.Count; i++)
        {
            if (this.Remotes[i].Kind is EntityKind.Player or EntityKind.Monster)
            {
                nearest.Offer(i, this.Remotes[i].Position);
            }
        }

        Passer[] around = new Passer[nearest.Count];
        for (int rank = 0; rank < around.Length; rank++)
        {
            RemoteEntityView remote = this.Remotes[nearest[rank]];
            bool player = remote.Kind == EntityKind.Player;
            around[rank] = new Passer(
                remote.NetworkId,
                remote.Position,
                player ? (ushort)0 : remote.ArchetypeId,
                remote.Rank == MonsterRank.Boss,
                player && remote.EquippedWeaponId is >= 440 and <= 442 ? remote.EquippedWeaponId : (ushort)0,
                player && remote.EquippedWeaponId == 403,
                Down: false,
                SwimState.Walking,
                this.Biome,
                this.Floor);
        }

        return around;
    }

    private WorldSoundFrame Compose() => new()
    {
        Listener = this.Position,
        Stance = new HeroStance(
            this.Position,
            this.JumpHeight,
            this.Swim,
            this.Biome,
            this.Floor,
            this.Action,
            this.Consumed,
            this.Effects,
            this.Aboard,
            this.Mount),
        Health = new HeroHealth(this.Health, this.MaxHealth, this.Dead),
        Purse = new HeroPurse(this.Gold, this.Diamonds, this.Bag, this.Level),
        Results = new WindowResults(
            this.WindowOpen,
            this.TraderOpen,
            this.Windows,
            this.Pings,
            this.Enchants,
            this.Enchanted,
            this.Repairs,
            this.Repaired),
        Around = new Surroundings(
            this.WorldId,
            this.WorldKind,
            this.Night,
            new Rainfall(this.Rain, RainPlace.OpenSky),
            TileSize,
            new NearbyFires(this.Furnace, this.Campfire),
            this.Doors,
            this.Strikes,
            this.StrikeAt,
            this.Severed),
        Line = new WaterLine(this.Fishing, this.Float, 0.3f, 0.2f),
        Fireworks = this.Sky(),
        Passers = this.Around(),
        Made = new MadeGoods((uint)this.CraftsDone, this.WindowOpen && this.FurnaceOutput > 0 ? new FurnaceOutput(1, 1, this.FurnaceOutput) : null),
    };
}
