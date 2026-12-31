// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.VectorArt.Compiled;
using Carbon.Graphics.Animation.Directions;

namespace Carbon.Desktop.Rendering.World.Boats;

/// <summary>A character this frame, as far as a boat cares.</summary>
/// <param name="Key">Who.</param>
/// <param name="Boat">The boat they are aboard, or <see langword="null"/> on foot.</param>
/// <param name="Foot">The point under their feet on the ground.</param>
/// <param name="Direction">The way they face.</param>
/// <param name="Velocity">Their velocity.</param>
internal readonly record struct BoatSailor(ulong Key, CompiledRideArt? Boat, Vector2 Foot, Direction8 Direction, Vector2 Velocity);
