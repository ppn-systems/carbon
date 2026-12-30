// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Rendering.Common;
using Carbon.Items.Catalog;
using Carbon.Items.Definitions;

namespace Carbon.Desktop.Rendering.World.Loot;

/// <summary>What a drop looks like this frame.</summary>
/// <param name="Rarity">The rarity of the item, from the client's item rules.</param>
/// <param name="Pose">Where the drop is in its fall.</param>
/// <param name="Time">Global animation time in seconds.</param>
/// <param name="ReduceFlashes">Softens the sparkle and the sheen.</param>
/// <param name="ReduceMotion">The star does not turn and the motes do not rise.</param>
/// <param name="Plain">Ring and one beam quad only (the Low preset).</param>
internal readonly record struct LootLook(
    ItemRarity Rarity,
    LootPose Pose,
    float Time,
    bool ReduceFlashes = false,
    bool ReduceMotion = false,
    bool Plain = false)
{
    /// <summary>The look of the drop <paramref name="remote"/> this frame.</summary>
    public static LootLook Of(ItemRules rules, in RemoteEntityView remote, LootDropTracker tracker, float time, ImpactFeelOptions feel, bool plain) => new(
        LootDropRenderer.RarityOf(rules, in remote),
        tracker.Pose(remote.NetworkId, time, feel.ReduceMotion),
        time,
        feel.ReduceFlashes,
        feel.ReduceMotion,
        plain);
}
