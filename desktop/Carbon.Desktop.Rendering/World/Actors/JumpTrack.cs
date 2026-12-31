// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Rendering.Effects;

namespace Carbon.Desktop.Rendering.World.Actors;

/// <summary>What a jump is read from and what it throws up, which every presenter of a figure holds together.</summary>
/// <param name="Motion">Where each figure is in its jump.</param>
/// <param name="Dust">The dust of the ground they leave and land on.</param>
internal readonly record struct JumpTrack(JumpMotionTracker Motion, JumpDustVfx Dust);
