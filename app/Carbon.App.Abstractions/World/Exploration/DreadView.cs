// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;

namespace Carbon.App.Abstractions.World.Exploration;

/// <summary>What the eye and the ear are shown of the dread in one frame; <see langword="default"/> is none.</summary>
/// <param name="Below">Whether the hero stands in the underworld.</param>
/// <param name="Level">The dread, from 0 to 1.</param>
/// <param name="Sign">The sign that runs.</param>
/// <param name="Silence">Whether the held breath after a sign is on.</param>
/// <param name="Creature">Where a creature that lies hidden near the hero is, if one does.</param>
public readonly record struct DreadView(bool Below, float Level, Sign Sign, bool Silence, Vector2? Creature = null);
