// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Diagnostics;
using System.Numerics;
using Carbon.Desktop.Abstractions.Configuration.Settings;
using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Hud.Settings.Mods;
using Carbon.Desktop.Hud.Settings.Pages;
using Carbon.Desktop.Ui.Menu.Widgets.Emblems;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.Ui.Skin.Panels;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Graphics.Windowing.Input;
using static Carbon.Desktop.Hud.Settings.SettingsModalLayout;

namespace Carbon.Desktop.Hud.Settings;

/// <summary>
/// The settings window, of the pause menu and of the menu's settings screen: it holds which page is open and gives that
/// page its input and its drawing, between the window's frame, heading, cross and Done button.
/// </summary>
internal sealed class SettingsModalWidget
{
    private SettingsPageView _page;
    private NineSliceUiSkin? _skin;
    private Vector2? _pointer;

    public SettingsModalWidget(UiSettingsStore store)
    {
        ArgumentNullException.ThrowIfNull(store);
        double Now() => this.Clock();
        this.Menu = new SettingsGameMenuPage(store, Now, this.SelectTab);
        this.Display = new SettingsDisplayPage(store, Now);
        this.Controls = new SettingsControlsPage(store);
        this.Audio = new SettingsAudioPage(store);
        this.Mods = new SettingsModsView(Now);
        this.Lan = new SettingsLanPage(Now);
        _page = this.Menu;
    }

    public SettingsGameMenuPage Menu { get; }

    /// <summary>Gets the Options page, whose rows the menu's hub tiles share.</summary>
    public SettingsDisplayPage Display { get; }

    public SettingsControlsPage Controls { get; }

    public SettingsAudioPage Audio { get; }

    public SettingsModsView Mods { get; }

    public SettingsAccountPage Account { get; } = new();

    public SettingsLanPage Lan { get; }

    /// <summary>Gets or sets the monotonic seconds the questions are timed by (tests).</summary>
    internal Func<double> Clock { get; set; } = static () => Stopwatch.GetElapsedTime(0).TotalSeconds;

    /// <summary>Gets the page that is open, and which one it is.</summary>
    internal SettingsPageView Open => _page;

    internal SettingsPage CurrentPage => _page.Id;

    /// <summary>Selects the Game Menu, Options, Controls, Audio, Mods, or Account page.</summary>
    public void SelectTab(SettingsPage page)
    {
        SettingsPageView selected = this.ViewOf(page);
        _ = _page.DismissQuestion();
        if (selected == _page)
        {
            this.Controls.Leave();
            return;
        }

        _page.Leave();
        _page = selected;
        selected.Enter();
    }

    /// <summary>Returns from a page back to the Game Menu; <see langword="false"/> on the Game Menu.</summary>
    public bool HandleEscape()
    {
        if (_page.DismissQuestion())
        {
            return true;
        }

        if (_page == this.Menu)
        {
            return false;
        }

        this.SelectTab(SettingsPage.Menu);
        return true;
    }

    /// <summary>Scrolls the list under the pointer on the Mods page.</summary>
    public bool HandleScroll(int wheelDelta, Vector2 mousePos, int viewportWidth, int viewportHeight, bool isOwnWorld = false)
    {
        (float ox, float oy, _, _) = this.ComputeFrame(viewportWidth, viewportHeight, isOwnWorld);
        return _page == this.Mods && wheelDelta != 0 && this.Mods.Scroll(wheelDelta, mousePos, ox, oy);
    }

    public bool ContainsPoint(Vector2 mousePos, int viewportWidth, int viewportHeight, bool isOwnWorld = false)
    {
        (float ox, float oy, float w, float h) = this.ComputeFrame(viewportWidth, viewportHeight, isOwnWorld);
        return _page.IsAsking || (mousePos.X >= ox && mousePos.X <= ox + w && mousePos.Y >= oy && mousePos.Y <= oy + h);
    }

    /// <summary>Gets the rectangle of keyboard stop <paramref name="index"/> outside a world.</summary>
    internal RectangleF FocusRect(int index, int viewportWidth, int viewportHeight)
    {
        (float ox, float oy, float w, _) = this.ComputeFrame(viewportWidth, viewportHeight);
        return index >= _page.FocusCount - 1 ? GetDoneButtonRect(ox, oy, w, _page.Id) : _page.RowRect(index, ox, oy);
    }

    /// <summary>Adds the keyboard stops of the open page over a world: its rows, Done, then the cross.</summary>
    internal void CollectStops(HudFocusTargets targets, int viewportWidth, int viewportHeight, SettingsModalContext context)
    {
        bool isOwnWorld = context.IsOwnWorld;
        this.Show(context);
        (float ox, float oy, float w, _) = this.ComputeFrame(viewportWidth, viewportHeight, isOwnWorld);
        _page.CollectStops(targets, ox, oy);
        if (_page.MovesOwnFocus)
        {
            return;
        }

        if (_page.HasDone)
        {
            targets.Add(GetDoneButtonRect(ox, oy, w, _page.Id, isOwnWorld));
        }

        targets.Add(this.CloseRect(viewportWidth, viewportHeight, isOwnWorld));
    }

    public SettingsModalAction HandleClick(Vector2 mousePos, int viewportWidth, int viewportHeight, SettingsModalContext context)
    {
        this.Show(context);
        if (_page.IsAsking)
        {
            SettingsModalAction answer = _page.AnswerQuestion(mousePos, viewportWidth, viewportHeight);
            if (answer == SettingsModalAction.OpenLan)
            {
                // The page of the door comes up to show the answer as it arrives.
                this.SelectTab(SettingsPage.Lan);
            }

            return answer;
        }

        (float ox, float oy, float w, _) = this.ComputeFrame(viewportWidth, viewportHeight, context.IsOwnWorld);
        bool close = context.InWorld && this.CloseRect(viewportWidth, viewportHeight, context.IsOwnWorld).Contains(mousePos);
        if (_page == this.Menu)
        {
            return close ? SettingsModalAction.Resume : _page.Click(mousePos, ox, oy);
        }

        // The cross of a page does what Done does.
        return close || GetDoneButtonRect(ox, oy, w, _page.Id, context.IsOwnWorld).Contains(mousePos)
            ? this.CloseSubPage()
            : _page.Click(mousePos, ox, oy);
    }

    /// <summary>Gives this frame's keys, and the pointer on the scrollbars, to the Mods page.</summary>
    internal SettingsModalAction UpdateModsPage(
        in KeyboardSnapshot keyboard, Vector2 pointer, bool leftPressed, bool leftDown, int viewportWidth, int viewportHeight, bool isOwnWorld)
    {
        if (_page != this.Mods)
        {
            return SettingsModalAction.None;
        }

        (float ox, float oy, _, _) = this.ComputeFrame(viewportWidth, viewportHeight, isOwnWorld);
        return this.Mods.Update(in keyboard, pointer, leftPressed, leftDown, ox, oy) switch
        {
            ModsPageRequest.Close => this.CloseSubPage(),
            ModsPageRequest.Changed => SettingsModalAction.SettingChanged,
            ModsPageRequest.None or _ => SettingsModalAction.None,
        };
    }

    public void DrawSkin(
        SpriteBatch spriteBatch, NineSliceUiSkin skin, int viewportWidth, int viewportHeight, Vector2? mouseScreenPos,
        SettingsModalContext context, ModPackIconCache? modIconCache = null, IGraphicsDevice? device = null)
    {
        ArgumentNullException.ThrowIfNull(spriteBatch);
        ArgumentNullException.ThrowIfNull(skin);

        // The question is drawn over the page's text, so it waits for the text pass.
        _skin = skin;
        _pointer = mouseScreenPos;
        this.Show(context);
        SettingsChrome.DrawSkin(
            _page, new SettingsSkinPass(spriteBatch, skin, mouseScreenPos, modIconCache, device), this.Panel(viewportWidth, viewportHeight, context));
    }

    internal RectangleF CloseRect(int viewportWidth, int viewportHeight, bool isOwnWorld)
    {
        (float ox, float oy, float w, float h) = this.ComputeFrame(viewportWidth, viewportHeight, isOwnWorld);
        return UiWindowFrame.CloseRect(new RectangleF(ox, oy, w, h));
    }

    /// <summary>Draws procedural vector geometry: the cross, and what the open page draws.</summary>
    public void DrawGeometry(
        GeometryBatch geometry, BitmapFont font, int viewportWidth, int viewportHeight, Vector2? mouseScreenPos,
        SettingsModalContext context, ModPackIconCache? modIconCache = null, IGraphicsDevice? device = null)
    {
        ArgumentNullException.ThrowIfNull(geometry);
        ArgumentNullException.ThrowIfNull(font);
        this.Show(context);
        SettingsChrome.DrawGeometry(
            _page, new SettingsGeometryPass(geometry, font, mouseScreenPos, modIconCache, device), this.Panel(viewportWidth, viewportHeight, context));
    }

    public void DrawText(
        SpriteBatch spriteBatch, BitmapFont font, int viewportWidth, int viewportHeight, SettingsModalContext context, bool showTitle = true)
    {
        ArgumentNullException.ThrowIfNull(spriteBatch);
        ArgumentNullException.ThrowIfNull(font);
        this.Show(context);
        SettingsChrome.DrawText(_page, spriteBatch, font, this.Panel(viewportWidth, viewportHeight, context), showTitle);
        if (_skin is { } skin)
        {
            _page.DrawQuestion(spriteBatch, skin, font, viewportWidth, viewportHeight, _pointer);
        }
    }

    // Done, or the cross: back to the Game Menu.
    private SettingsModalAction CloseSubPage()
    {
        this.SelectTab(SettingsPage.Menu);
        return SettingsModalAction.SettingChanged;
    }

    private void Show(SettingsModalContext context) => this.Display.Context = this.Menu.Context =
        this.Mods.Context = this.Controls.Context = this.Audio.Context = this.Account.Context = this.Lan.Context = context;

    private SettingsPageView ViewOf(SettingsPage page) => page switch
    {
        SettingsPage.Options => this.Display,
        SettingsPage.Controls => this.Controls,
        SettingsPage.Audio => this.Audio,
        SettingsPage.Mods => this.Mods,
        SettingsPage.Account => this.Account,
        SettingsPage.Lan => this.Lan,
        SettingsPage.Menu or _ => this.Menu,
    };

    private RectangleF Panel(int viewportWidth, int viewportHeight, SettingsModalContext context)
    {
        (float ox, float oy, float w, float h) = this.ComputeFrame(viewportWidth, viewportHeight, context.IsOwnWorld);
        return new RectangleF(ox, oy, w, h);
    }

    private (float Ox, float Oy, float Width, float Height) ComputeFrame(int viewportWidth, int viewportHeight, bool isOwnWorld = false) =>
        Frame(_page.Id, viewportWidth, viewportHeight, isOwnWorld);
}
