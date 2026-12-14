// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Bounties;

/// <summary>
/// Visual theme for one bounty rank tier.
/// </summary>
internal readonly record struct BountyTierStyle(
    ColorRgba Accent,
    ColorRgba Fill,
    ColorRgba Rim);
