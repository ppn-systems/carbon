// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.World.Flight.Backdrop;

/// <summary>A short line of wind: the cell it starts on and how long it is.</summary>
internal readonly record struct WindLine(int X, int Y, int Length);
