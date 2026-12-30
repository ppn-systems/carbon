// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;

namespace Carbon.Desktop.Audio.Environment;

/// <summary>The fires within earshot.</summary>
/// <param name="Furnace">Middle of the nearest lit furnace, or <see langword="null"/>.</param>
/// <param name="Campfire">Middle of the nearest campfire, or <see langword="null"/>.</param>
public readonly record struct NearbyFires(Vector2? Furnace, Vector2? Campfire);
