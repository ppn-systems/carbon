// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Contracts.Maps.Building;
using Carbon.Desktop.Audio.Creatures;
using Carbon.Maps.Biomes;
using Carbon.Maps.Hydrology;

namespace Carbon.Desktop.Audio.Tracking;

/// <summary>Another player or a monster near the camera: who, where, what is under them and how they move.</summary>
/// <param name="NetworkId">Who.</param>
/// <param name="Position">Drawn position in world pixels.</param>
/// <param name="Archetype">The monster's archetype; 0 for a player.</param>
/// <param name="Boss">Whether the monster is a boss.</param>
/// <param name="Mount">The animal a player rides, by its item; 0 on foot.</param>
/// <param name="Aboard">Whether a player stands on a boat.</param>
/// <param name="Down">Whether they lie dead or are in the air: neither steps.</param>
/// <param name="Swim">Water state.</param>
/// <param name="Biome">Biome under them.</param>
/// <param name="Floor">Floor structure under them.</param>
public readonly record struct Passer(
    ulong NetworkId,
    Vector2 Position,
    ushort Archetype,
    bool Boss,
    ushort Mount,
    bool Aboard,
    bool Down,
    SwimState Swim,
    BiomeKind Biome,
    StructureKind Floor)
{
    /// <summary>Gets whether a boat, a mount or water carries them, so that most acts of the hands do not show.</summary>
    internal bool Carried => this.Aboard || this.Mount != 0 || this.Swim != SwimState.Walking;

    /// <summary>Gets how they are heard to move now.</summary>
    internal Gait Gait
    {
        get
        {
            if (this.Down || this.Swim is SwimState.Swimming or SwimState.Diving)
            {
                return Gait.None;
            }

            if (this.Aboard)
            {
                return Gait.Boat;
            }

            if (this.Archetype != 0)
            {
                return CreatureGaits.Of(this.Archetype, this.Boss) ?? Gait.None;
            }

            return this.Mount == 0 ? Gait.Feet : MountGaits.Of(this.Mount) ?? Gait.Feet;
        }
    }
}
