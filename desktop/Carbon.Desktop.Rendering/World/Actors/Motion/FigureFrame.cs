// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.VectorArt.Animation;

namespace Carbon.Desktop.Rendering.World.Actors.Motion;

/// <summary>What is drawn of a figure this frame: the clip, its time and the layers over it.</summary>
internal readonly record struct FigureFrame(string Clip, float Time, bool Normalized, RigPoseLayers Layers);
