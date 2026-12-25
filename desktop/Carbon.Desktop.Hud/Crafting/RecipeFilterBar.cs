// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Hud.Character;
using Carbon.Desktop.Hud.Windows;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using static Carbon.Desktop.Hud.Crafting.CraftingModalLayout;

namespace Carbon.Desktop.Hud.Crafting;

/// <summary>The filters over the recipe list: the category tabs, the ready box, the search line and the count.</summary>
internal sealed class RecipeFilterBar(RecipeBrowser browser)
{
    private readonly UiTabStrip _tabs = new();
    private readonly CraftingText _text = new();

    /// <summary>Gives the search box the focus a click gives it; returns whether the click was on it.</summary>
    public bool ClickSearch(Vector2 mouse, in PlayerModalLayout layout)
    {
        browser.SearchInput.IsFocused = GetSearchRect(in layout).Contains(mouse);
        if (browser.SearchInput.IsFocused && UiTextField.ClearRect(GetSearchRect(in layout)).Contains(mouse))
        {
            browser.SearchInput.Clear();
        }

        return browser.SearchInput.IsFocused;
    }

    /// <summary>Takes a click on a tab or the ready box; returns whether a filter changed.</summary>
    public bool ClickFilter(Vector2 mouse, in PlayerModalLayout layout)
    {
        int tab = UiTabStrip.HitTest(GetTabsRect(in layout), CraftingText.TabKeys.Length, mouse);
        if (tab >= 0)
        {
            browser.Show((CraftingCategory)tab);
            return true;
        }

        if (!GetReadyRect(in layout).Contains(mouse))
        {
            return false;
        }

        browser.ToggleReadyOnly();
        return true;
    }

    public void CollectFocus(HudFocusTargets targets, in PlayerModalLayout layout)
    {
        for (int i = 0; i < CraftingText.TabKeys.Length; i++)
        {
            targets.Add(GetFilterTabRect(in layout, i));
        }

        targets.Add(GetReadyRect(in layout));
        targets.Add(GetSearchRect(in layout));
    }

    public void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, in PlayerModalLayout layout, Vector2? mouse, float time, bool reduceMotion)
    {
        _tabs.Draw(spriteBatch, skin, GetTabsRect(in layout), CraftingText.TabKeys.Length, (int)browser.Category, time, reduceMotion);
        RectangleF ready = GetReadyRect(in layout);
        UiCheckBox.Draw(spriteBatch, skin, in ready, browser.ReadyOnly, mouse is { } over && ready.Contains(over));
        RectangleF search = GetSearchRect(in layout);
        UiTextField.Draw(spriteBatch, skin, in search, browser.SearchInput, mouse is { } on && search.Contains(on), magnifier: true, clearable: true);
    }

    public void DrawText(SpriteBatch spriteBatch, NineSliceUiSkin skin, BitmapFont font, in PlayerModalLayout layout, int total)
    {
        for (int i = 0; i < CraftingText.TabKeys.Length; i++)
        {
            UiTabStrip.DrawText(
                spriteBatch, font, GameText.Get(CraftingText.TabKeys[i]), GetTabsRect(in layout),
                i, CraftingText.TabKeys.Length, i == (int)browser.Category);
        }

        UiCheckBox.DrawText(spriteBatch, font, GameText.Get("craft.ready"), GetReadyRect(in layout), browser.ReadyOnly);
        UiTextField.DrawText(
            spriteBatch, skin, font, GetSearchRect(in layout), browser.SearchInput, GameText.Get("craft.search"), magnifier: true, clearable: true);
        RectangleF count = GetCountRect(in layout);
        NineSliceUiSkin.DrawCenteredTruncatedText(
            spriteBatch,
            font,
            _text.Count(browser.List.Count, total),
            in count,
            count.Width,
            UiPalette.TextMuted,
            UiPalette.TextOutline,
            UiMetrics.CaptionScale);
    }
}
