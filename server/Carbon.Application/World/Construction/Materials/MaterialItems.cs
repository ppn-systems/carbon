// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Core;
using Carbon.Items.Definitions;

namespace Carbon.Application.World.Construction.Materials;

/// <summary>The item a material code of <c>structures.json</c> names under the world's current item rules.</summary>
internal static class MaterialItems
{
    public static bool TryResolve(WorldTables tables, string code, out uint itemId, out int maxStack)
    {
        if (tables.ItemRules.ItemCatalog.TryGetByCode(code, out ItemCatalogEntry? entry))
        {
            itemId = entry.Id;
            maxStack = entry.MaxStack;
            return true;
        }

        itemId = 0;
        maxStack = 0;
        return false;
    }
}
