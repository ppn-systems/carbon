// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Progression.Config;

/// <summary>Where a power stands between its realm and the next one.</summary>
/// <param name="Current">The realm the power is in.</param>
/// <param name="Next">The realm after it; <see langword="null"/> in the last one.</param>
/// <param name="Share">The way from this realm's threshold to the next one's, 0 to 1; 1 in the last realm.</param>
public readonly record struct PowerRealmProgress(PowerRealmTierConfig Current, PowerRealmTierConfig? Next, float Share);
