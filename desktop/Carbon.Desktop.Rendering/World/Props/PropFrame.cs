// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Rendering.Common;

namespace Carbon.Desktop.Rendering.World.Props;

/// <summary>The moment the blows of a frame are shown at.</summary>
/// <param name="Dt">Frame seconds.</param>
/// <param name="AnimTime">The renderer's clock.</param>
/// <param name="Feel">ReduceMotion keeps a tree standing; Screen Shake off keeps the view still.</param>
/// <param name="Low">Whether the Low preset leaves out what falls and flies.</param>
internal readonly record struct PropFrame(float Dt, float AnimTime, ImpactFeelOptions Feel = default, bool Low = false);
