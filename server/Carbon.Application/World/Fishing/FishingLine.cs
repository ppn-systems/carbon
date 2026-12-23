// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Contracts.Items;
using Carbon.Maps.Biomes;

namespace Carbon.Application.World.Fishing;

/// <summary>One player's running cast (ADR-083). <c>default</c> means no cast.</summary>
internal struct FishingLine
{
    /// <summary><see cref="FishingPhase.Waiting"/> or <see cref="FishingPhase.Bite"/> while a cast runs.</summary>
    public FishingPhase Phase;

    /// <summary>Water tile of the float.</summary>
    public int TileX;

    /// <summary>Water tile of the float.</summary>
    public int TileY;

    /// <summary>Tick the fish bites.</summary>
    public ulong BiteTick;

    /// <summary>Rod item in the hand at the cast.</summary>
    public uint RodItemId;

    /// <summary>Hotbar slot of the rod.</summary>
    public byte Slot;

    /// <summary>Where the fisher stood.</summary>
    public Vector2 Origin;

    /// <summary>The fisher's health at the last check: any drop breaks the cast.</summary>
    public float Health;

    /// <summary>Biome under the fisher's feet at the cast.</summary>
    public BiomeKind Biome;

    /// <summary>Gets whether a cast runs.</summary>
    public readonly bool IsActive => this.Phase != FishingPhase.None;
}
