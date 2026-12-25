// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World.Construction;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Maps.Building.Structures;

namespace Carbon.Desktop.Hud.Build;

/// <summary>The palette's tabs: one per category of pieces, and the orders.</summary>
internal sealed class BuildCategoryTabs
{
    public const int Count = 7;

    private static readonly StructureCategory[] s_categories =
    [
        StructureCategory.Wall,
        StructureCategory.Door,
        StructureCategory.Floor,
        StructureCategory.Pillar,
        StructureCategory.Station,
        StructureCategory.Furniture,
    ];

    private static readonly string[] s_keys =
    [
        "build.palette.cat.wall",
        "build.palette.cat.door",
        "build.palette.cat.floor",
        "build.palette.cat.pillar",
        "build.palette.cat.station",
        "build.palette.cat.furniture",
        "build.palette.cat.orders",
    ];

    private readonly UiTabStrip _strip = new();

    public static bool TryClick(Vector2 mouse, in RectangleF panel, BuildPaletteState state)
    {
        int tab = UiTabStrip.HitTest(BuildPaletteLayout.GetTabsRect(in panel), Count, mouse);
        if (tab < 0)
        {
            return false;
        }

        if (tab < s_categories.Length)
        {
            state.SelectCategory(s_categories[tab]);
        }
        else
        {
            state.SelectOrderTool(state.IsOrdersTabSelected ? state.ToolMode : BuildToolMode.Demolish);
        }

        return true;
    }

    public void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, in RectangleF panel, BuildPaletteState state, float time, bool reduceMotion) =>
        _strip.Draw(spriteBatch, skin, BuildPaletteLayout.GetTabsRect(in panel), Count, Active(state), time, reduceMotion);

    public static void DrawText(SpriteBatch spriteBatch, BitmapFont font, in RectangleF panel, BuildPaletteState state)
    {
        for (int tab = 0; tab < Count; tab++)
        {
            UiTabStrip.DrawText(spriteBatch, font, GameText.Get(s_keys[tab]), BuildPaletteLayout.GetTabsRect(in panel), tab, Count, tab == Active(state));
        }
    }

    private static int Active(BuildPaletteState state)
    {
        if (state.IsOrdersTabSelected)
        {
            return s_categories.Length;
        }

        for (int i = 0; i < s_categories.Length; i++)
        {
            if (s_categories[i] == state.ActiveCategory)
            {
                return i;
            }
        }

        return 0;
    }
}
