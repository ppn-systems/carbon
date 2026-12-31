// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.World.Shots.Shapes;

/// <summary>A drawing of one shot, facing east and facing south-east, one character an art pixel.</summary>
/// <param name="East">The rows facing east.</param>
/// <param name="SouthEast">The rows facing south-east.</param>
internal sealed record ShotDrawing(string[] East, string[] SouthEast);
