// Copyright (c) 2026 PPN Systems. All rights reserved.

using Silk.NET.Maths;
using Silk.NET.Windowing;

namespace Carbon.Graphics.Windowing.Silk.Window;

/// <summary>The native window properties that make up one display mode on one monitor.</summary>
/// <param name="State">Window state; <see cref="WindowState.Fullscreen"/> ignores <paramref name="Position"/> and <paramref name="Size"/>.</param>
/// <param name="Border">Window border.</param>
/// <param name="Position">Client area origin in screen coordinates.</param>
/// <param name="Size">Client area size in screen coordinates.</param>
public readonly record struct DisplayModePlan(WindowState State, WindowBorder Border, Vector2D<int> Position, Vector2D<int> Size);
