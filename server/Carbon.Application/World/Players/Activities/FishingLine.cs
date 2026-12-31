// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Adventures.Fishing;
using Carbon.Maps.Biomes;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Players.Activities;

/// <summary>One player's running cast (ADR-083). <c>default</c> means no cast.</summary>
internal struct FishingLine
{
    /// <summary><see cref="FishingPhase.Waiting"/>, <see cref="FishingPhase.Bite"/> or <see cref="FishingPhase.Fighting"/> while a cast runs.</summary>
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

    /// <summary>Where the fisher stood, and their health at the last check: moving or losing it breaks the cast.</summary>
    public StandingStill Still;

    /// <summary>Item id of the bait on the hook, or <c>0</c>. The wait was rolled with it; the bite spends one (ADR-209).</summary>
    public uint BaitId;

    /// <summary>Biome under the fisher's feet at the cast.</summary>
    public BiomeKind Biome;

    /// <summary>The contest after the strike; <see langword="null"/> before it.</summary>
    public FishFight? Fight;

    /// <summary>Gets whether a cast runs.</summary>
    public readonly bool IsActive => Phase != FishingPhase.None;
}
