// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;

namespace Carbon.Desktop.Rendering.World.Underground.Motherlode;

/// <summary>One rock of the mass of a motherlode, from the middle of its tile.</summary>
/// <param name="BreaksAt">The stage it breaks at, from 1.</param>
/// <param name="Ridge">A point inside it, where its faces meet.</param>
/// <param name="Outline">Its corners, round the ridge.</param>
/// <param name="Ores">The crystals that show on it.</param>
internal sealed record MotherlodeLump(int BreaksAt, Vector2 Ridge, Vector2[] Outline, MotherlodeCrystal[] Ores);
