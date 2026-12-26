// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Hydrology;

namespace Carbon.Desktop.Audio;

/// <summary>
/// One frame of the world state the audio director reacts to (ADR-057). The scene fills it from the session each
/// frame; the director only compares it with the previous frame, so it never touches the network session itself.
/// </summary>
public struct WorldSoundFrame
{
    /// <summary>Gets or sets the listener (camera centre) in world pixels.</summary>
    public Vector2 Listener { get; set; }

    /// <summary>Gets or sets the size of a map tile in world pixels.</summary>
    public float TileSize { get; set; }

    /// <summary>Gets or sets the hero's health.</summary>
    public float Health { get; set; }

    /// <summary>Gets or sets the hero's maximum health (0 while unknown).</summary>
    public float MaxHealth { get; set; }

    /// <summary>Gets or sets the local hero position.</summary>
    public Vector2 PlayerPosition { get; set; }

    /// <summary>Gets or sets a value indicating whether the hero is walking this frame.</summary>
    public bool Moving { get; set; }

    /// <summary>Gets or sets a value indicating whether the hero is sprinting.</summary>
    public bool Sprinting { get; set; }

    /// <summary>Gets or sets the jump height (0 = grounded).</summary>
    public float JumpHeight { get; set; }

    /// <summary>Gets or sets the water state.</summary>
    public SwimState Swim { get; set; }

    /// <summary>Gets or sets the biome under the hero.</summary>
    public BiomeKind Biome { get; set; }

    /// <summary>Gets or sets the floor structure under the hero (<see cref="StructureKind.None"/> = ground).</summary>
    public StructureKind Floor { get; set; }

    /// <summary>Gets or sets a value indicating whether it is night.</summary>
    public bool Night { get; set; }

    /// <summary>Gets or sets the rain intensity (0..1).</summary>
    public float Rain { get; set; }

    /// <summary>Gets or sets the zone kind (Skyhaven town hub, overworld, dungeon).</summary>
    public WorldKind WorldKind { get; set; }

    /// <summary>Gets or sets the zone id (a change means portal or airship travel).</summary>
    public string WorldId { get; set; }

    /// <summary>Gets or sets the local action.</summary>
    public ActionState Action { get; set; }

    /// <summary>Gets or sets what the consumable in use sounds like.</summary>
    public ConsumedSound Consumed { get; set; }

    /// <summary>Gets or sets a value indicating whether the hero is dead.</summary>
    public bool Dead { get; set; }

    /// <summary>Gets or sets the hero level.</summary>
    public int Level { get; set; }

    /// <summary>Gets or sets the gold balance.</summary>
    public long Gold { get; set; }

    /// <summary>Gets or sets the diamond balance.</summary>
    public long Diamonds { get; set; }

    /// <summary>Gets or sets the total item count in the bag.</summary>
    public int BagItemCount { get; set; }

    /// <summary>Gets or sets the count of party pings received (ADR-122).</summary>
    public uint PingSerial { get; set; }

    /// <summary>Gets or sets a value indicating whether a window is open.</summary>
    public bool WindowOpen { get; set; }

    /// <summary>Gets or sets a value indicating whether the open window is the trader's.</summary>
    public bool TraderOpen { get; set; }

    /// <summary>Gets or sets the count of changes of the open window (a change is a window opening or closing).</summary>
    public uint WindowSerial { get; set; }

    /// <summary>Gets or sets a value indicating whether a lit furnace is near (see <see cref="FurnacePosition"/>).</summary>
    public bool HasLitFurnace { get; set; }

    /// <summary>Gets or sets the nearest lit furnace position.</summary>
    public Vector2 FurnacePosition { get; set; }

    /// <summary>Gets or sets a value indicating whether a campfire is near (see <see cref="CampfirePosition"/>).</summary>
    public bool HasCampfire { get; set; }

    /// <summary>Gets or sets the nearest campfire position.</summary>
    public Vector2 CampfirePosition { get; set; }

    /// <summary>Gets or sets the enchant result serial (a change is a new result).</summary>
    public uint EnchantSerial { get; set; }

    /// <summary>Gets or sets a value indicating whether the latest enchant succeeded.</summary>
    public bool EnchantSucceeded { get; set; }

    /// <summary>Gets or sets the repair result serial.</summary>
    public uint RepairSerial { get; set; }

    /// <summary>Gets or sets a value indicating whether the latest repair succeeded.</summary>
    public bool RepairSucceeded { get; set; }

    /// <summary>Gets or sets the doors within earshot that opened or shut this frame (see <see cref="DoorSounds"/>).</summary>
    public ReadOnlyMemory<DoorMove> DoorsMoved { get; set; }

    /// <summary>Gets or sets the local player's line in the water (a new bite is a splash).</summary>
    public FishingView Fishing { get; set; }

    /// <summary>Gets or sets the float position in world pixels, meaningful while <see cref="Fishing"/> is active.</summary>
    public Vector2 FloatPosition { get; set; }

    /// <summary>Gets or sets the seconds from a cast until its float is seen on the water.</summary>
    public float FloatLandsAfter { get; set; }

    /// <summary>Gets or sets the seconds from a catch until the fish is seen to break the water.</summary>
    public float FishBreaksAfter { get; set; }

    /// <summary>Gets or sets how many lightning strikes have landed (a change is a strike's sound).</summary>
    public uint LandedStrikes { get; set; }

    /// <summary>Gets or sets where the latest strike landed.</summary>
    public Vector2 StrikePosition { get; set; }

    /// <summary>Gets or sets the local actor's active replicated status visual bitmask (ADR-067).</summary>
    public ActorVisualEffectMask LocalVisualEffects { get; set; }
}
