// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.App.Rendering.World;

/// <summary>What a charge is allowed to do to the eyes, from the settings and the quality.</summary>
internal readonly record struct ChargeFeel(bool ReduceFlashes, bool ReduceMotion, bool Plain);
