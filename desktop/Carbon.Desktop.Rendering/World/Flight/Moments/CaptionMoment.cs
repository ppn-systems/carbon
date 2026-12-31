// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.World.Flight.Moments;

/// <summary>Where the caption stands.</summary>
/// <param name="Shown">Its opacity.</param>
/// <param name="Place">How far it stands from its place while it enters or leaves, 1 in place.</param>
internal readonly record struct CaptionMoment(float Shown, float Place);
