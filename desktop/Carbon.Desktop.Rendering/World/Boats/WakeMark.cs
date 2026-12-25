// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;

namespace Carbon.Desktop.Rendering.World.Boats;

/// <summary>A mark a stern left on the water.</summary>
/// <param name="Position">Where the stern was, which it keeps.</param>
/// <param name="Heading">The way the boat went then, of length 1.</param>
/// <param name="Born">When, on the render clock.</param>
/// <param name="Beam">The width of the boat that left it, so the water needs nothing more of the boat.</param>
/// <param name="Travelled">How far the boat had gone then, which says how far behind the stern the mark lies now.</param>
internal readonly record struct WakeMark(Vector2 Position, Vector2 Heading, float Born, float Beam, float Travelled);
