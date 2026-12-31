// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.Overlays.LootAndFishing;

/// <summary>The names of one heap of drops as one block, before it has its place.</summary>
/// <param name="Key">The drop nearest the icons, by the number it was asked with; it stands for the heap.</param>
/// <param name="Block">The room the names take on screen over the heap.</param>
/// <param name="Feet">The screen y under the heap.</param>
/// <param name="FirstLine">The first of its lines.</param>
/// <param name="Lines">How many lines it has.</param>
internal readonly record struct LootHeap(int Key, RectangleF Block, float Feet, int FirstLine, int Lines);
