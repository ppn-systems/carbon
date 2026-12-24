// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Items.Catalog;

namespace Carbon.Desktop.VectorArt.Characters;

/// <summary>
/// Which worn items have a shape of their own; every other item draws the plain piece of its slot.
/// </summary>
internal static class WornArmorModels
{
    internal static bool IsLeatherCap(ushort headId) => headId == StarterGameCatalog.LeatherCap;

    internal static bool IsIronHelmet(ushort headId) => headId == StarterGameCatalog.IronHelmet;

    internal static bool IsCrystalCrown(ushort headId) => headId == StarterGameCatalog.CrystalCrown;

    internal static bool IsIronChestplate(ushort chestId) => chestId == StarterGameCatalog.IronChestplate;

    internal static bool IsCrystalRobe(ushort chestId) => chestId == StarterGameCatalog.CrystalRobe;
}
