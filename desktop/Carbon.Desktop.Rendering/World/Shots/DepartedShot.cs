// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;

namespace Carbon.Desktop.Rendering.World.Shots;

/// <summary>A shot that was on the screen a frame ago and is gone: where it was last seen and which way it flew.</summary>
internal readonly record struct DepartedShot(ushort Number, Vector2 At, Vector2 Way);
