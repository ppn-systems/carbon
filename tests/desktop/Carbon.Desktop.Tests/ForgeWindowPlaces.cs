// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.App.Hud.Crafting.Enchanting;
using Carbon.App.Hud.Crafting.Enhancing;
using Carbon.App.Hud.Crafting.Forge;
using Carbon.App.Hud.Crafting.Gems;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Tests;

/// <summary>Where the forge window's controls stand, by what they are: the record of its answers moves only these.</summary>
internal static class ForgeWindowPlaces
{
    public const int Width = 1280;
    public const int Height = 720;

    private static (float Ox, float Oy) Origin => ForgeAnvilLayout.ComputeOrigin(Width, Height);

    public static RectangleF Tab(int tab) => ForgeAnvilLayout.GetTabRect(Origin.Ox, Origin.Oy, tab);

    public static RectangleF Close => ForgeAnvilLayout.GetCloseButtonRect(Origin.Ox, Origin.Oy);

    /// <summary>The place of the <paramref name="index"/>th listed piece, counting from the top of what shows.</summary>
    public static RectangleF Piece(int index) => ForgeAnvilLayout.GetGearCellRect(Origin.Ox, Origin.Oy, index);

    public static RectangleF Protection(int index, int count) => EnhanceLayout.GetProtectionRect(Origin.Ox, Origin.Oy, index, count);

    public static RectangleF ActionButton => ForgeAnvilLayout.GetForgeButtonRect(Origin.Ox, Origin.Oy);

    public static RectangleF Line(int index) => EnchantingLayout.LineRect(Origin.Ox, Origin.Oy, index);

    public static RectangleF Choice(int index) => EnchantingLayout.ChoiceRect(Origin.Ox, Origin.Oy, index);

    public static RectangleF Socket(int index) => SocketLayout.SocketRect(Origin.Ox, Origin.Oy, index, 2);

    public static RectangleF Kind(int place) => SocketLayout.KindRect(Origin.Ox, Origin.Oy, place);

    /// <summary>The cell of a level, under the one row of kinds the record's bag fills.</summary>
    public static RectangleF Level(int place) => SocketLayout.LevelRect(Origin.Ox, Origin.Oy, new ShelfShape(1, 1), place);
}
