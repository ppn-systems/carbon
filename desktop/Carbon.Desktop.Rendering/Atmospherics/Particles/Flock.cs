// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;

namespace Carbon.Desktop.Rendering.Atmospherics.Particles;

/// <summary>A flock over the land at a moment.</summary>
/// <param name="Number">Which flock it is, for its formation and wings.</param>
/// <param name="Leader">Where its first bird flies, in the world.</param>
/// <param name="Birds">Its birds, three to five.</param>
internal readonly record struct Flock(int Number, Vector2 Leader, int Birds);
