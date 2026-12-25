// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Items.Harvesting;

/// <summary>What of the one who breaks a prop changes what it gives.</summary>
/// <param name="NetworkId">Their id: the rolls of their yield lines and blessing are their own.</param>
/// <param name="BonusYieldChance">Chance of one more of what the prop gives (ADR-052).</param>
/// <param name="RareFindChance">Chance of a rare find (ADR-052).</param>
/// <param name="YieldMultiplier">Factor of a blessing (ADR-126 D11); 1 for none.</param>
public readonly record struct Harvester(ulong NetworkId, float BonusYieldChance, float RareFindChance, float YieldMultiplier);
