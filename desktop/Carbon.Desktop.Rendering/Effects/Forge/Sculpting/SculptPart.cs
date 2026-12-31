// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;

namespace Carbon.Desktop.Rendering.Effects.Forge.Sculpting;

/// <summary>One part of a prop: a convex outline in cells and its material. Later parts cover earlier ones.</summary>
internal readonly record struct SculptPart(Material Material, Vector2[] Points);
