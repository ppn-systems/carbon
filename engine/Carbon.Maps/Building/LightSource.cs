// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Maps.Building;

/// <summary>A light-giving structure as the grid indexes it: its tile and how many tiles its light reaches.</summary>
internal readonly record struct LightSource(int X, int Y, int Radius);
