// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.Ui.Skin.Elements;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using static Carbon.Desktop.Hud.Crafting.CraftingModalLayout;

namespace Carbon.Desktop.Hud.Crafting.Recipes;

/// <summary>The filters over the recipe list: the category tabs, the ready box, the search line and the count.</summary>
internal sealed class RecipeFilterBar(RecipeBrowser browser)
{
    private readonly UiTabStrip _tabs = new();
    private readonly CraftingText _text = new();

    /// <summary>Gives the search box the focus a click gives it; returns whether the click was on it.</summary>
    public bool ClickSearch(Vector2 mouse, in PlayerModalLayout layout)
    {
        RectangleF search = this.Search(in layout);
        browser.SearchInput.IsFocused = search.Contains(mouse);
        if (browser.SearchInput.IsFocused && UiTextField.ClearRect(search).Contains(mouse))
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

        if (browser.Station is not null && GetAllRect(in layout).Contains(mouse))
        {
            browser.ShowStation(null);
            return true;
        }

        if (!GetReadyRect(in layout).Contains(mouse))
        {
            return false;
        }

        browser.ToggleReadyOnly();
        return true;
    }

    private RectangleF Search(in PlayerModalLayout layout) => GetSearchRect(in layout, browser.Station is not null);

    public void CollectFocus(HudFocusTargets targets, in PlayerModalLayout layout)
    {
        for (int i = 0; i < CraftingText.TabKeys.Length; i++)
        {
            targets.Add(GetFilterTabRect(in layout, i));
        }

        targets.Add(GetReadyRect(in layout));
        if (browser.Station is not null)
        {
            targets.Add(GetAllRect(in layout));
        }

        targets.Add(this.Search(in layout));
    }

    public void DrawSkin(
        SpriteBatch spriteBatch, NineSliceUiSkin skin, in PlayerModalLayout layout, Vector2? mouse, float time, bool reduceMotion, bool pointerDown = false)
    {
        _tabs.Draw(spriteBatch, skin, GetTabsRect(in layout), CraftingText.TabKeys.Length, (int)browser.Category, time, reduceMotion);
        RectangleF ready = GetReadyRect(in layout);
        UiCheckBox.Draw(spriteBatch, skin, in ready, browser.ReadyOnly, mouse is { } over && ready.Contains(over));
        if (browser.Station is not null)
        {
            RectangleF all = GetAllRect(in layout);
            UiButton.Draw(spriteBatch, skin, in all, UiButtonKind.Secondary, UiButton.Resolve(in all, mouse, pointerDown));
        }

        RectangleF search = this.Search(in layout);
        UiTextField.Draw(spriteBatch, skin, in search, browser.SearchInput, mouse is { } on && search.Contains(on), magnifier: true, clearable: true);
    }

    public void DrawText(
        SpriteBatch spriteBatch, NineSliceUiSkin skin, BitmapFont font, in PlayerModalLayout layout, int total, float headerRight)
    {
        for (int i = 0; i < CraftingText.TabKeys.Length; i++)
        {
            UiTabStrip.DrawText(
                spriteBatch, font, GameText.Get(CraftingText.TabKeys[i]), GetTabsRect(in layout),
                i, CraftingText.TabKeys.Length, i == (int)browser.Category);
        }

        UiCheckBox.DrawText(spriteBatch, font, GameText.Get("craft.ready"), GetReadyRect(in layout), browser.ReadyOnly);
        if (browser.Station is not null)
        {
            RectangleF all = GetAllRect(in layout);
            UiText.DrawCenteredTruncatedText(
                spriteBatch, font, GameText.Get("craft.show_all"), in all, all.Width - UiMetrics.Space2, UiPalette.TextPrimary, UiPalette.TextOutline, UiMetrics.CaptionScale);
        }

        UiTextField.DrawText(
            spriteBatch, skin, font, this.Search(in layout), browser.SearchInput, GameText.Get("craft.search"), magnifier: true, clearable: true);
        RectangleF count = GetCountRect(in layout, headerRight);
        UiText.DrawCenteredTruncatedText(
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
