// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;

namespace Carbon.App.Audio.Environment;

/// <summary>The sources of a lasting sound within earshot: fires, and the draught of a deep shaft.</summary>
/// <param name="Furnace">Middle of the nearest lit furnace, or <see langword="null"/>.</param>
/// <param name="Campfire">Middle of the nearest campfire, or <see langword="null"/>.</param>
/// <param name="Shaft">Middle of the nearest deep shaft or ascent, where the wind is heard, or <see langword="null"/>.</param>
public readonly record struct NearbyFires(Vector2? Furnace, Vector2? Campfire, Vector2? Shaft = null);
