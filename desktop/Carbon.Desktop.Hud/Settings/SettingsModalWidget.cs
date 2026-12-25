// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Numerics;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Hud.Rift;
using Carbon.Desktop.Ui.Menu.Widgets;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Windowing.Input;
using Silk.NET.Input;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.OpenGL.Abstractions;
using static Carbon.Desktop.Hud.Settings.SettingsModalLayout;

namespace Carbon.Desktop.Hud.Settings;

/// <summary>
/// Minecraft-style Pause &amp; Options hierarchy (<c>[ESC]</c>): Page 0 (<c>Game Menu</c>) with Back to Game, side-by-side
/// Options, Music &amp; Sounds &amp; Controls, and Back to Title Screen; delegating tab rendering &amp; input to focused pages (SRP).
/// </summary>
internal sealed class SettingsModalWidget
{
    private readonly KeyCapture _capture = new();
    private readonly SettingsControlsPage _controls = new();
    private readonly CachedText _languageButtonText = new();
    private readonly LeaveConfirm _leaveRun = new();
    private readonly LocalCheatsConfirmDialog _cheatsConfirmDialog = new();
    private readonly SettingsModsPage _mods = new();
    private SettingsPage _page = SettingsPage.Menu;

    /// <summary>Gets or sets the audio output devices offered by the Output row (empty = system default only).</summary>
    public IReadOnlyList<string> AudioDevices { get; set; } = [];

    /// <summary>Gets or sets the server/local community mod list state bound to the Mods tab (ADR-071).</summary>
    public SettingsModState ModState { get; set; } = new();

    /// <summary>Gets or sets the form of the Account page (ADR-127).</summary>
    public SettingsAccountForm AccountForm { get; set; } = new();

    /// <summary>Gets or sets whether a tower or rift run can be left from the Game Menu.</summary>
    public bool CanLeaveRun { get; set; }

    /// <summary>Gets or sets the monotonic seconds the leave question is timed by (tests).</summary>
    internal Func<double> Clock { get; set; } = static () => Stopwatch.GetElapsedTime(0).TotalSeconds;

    /// <summary>Gets the active page of the Settings modal (for tests).</summary>
    internal SettingsPage CurrentPage => _page;

    /// <summary>Gets whether the Controls page is waiting for a key.</summary>
    internal bool IsCapturingKey => _capture.Action is not null;

    /// <summary>Gets the action waiting for a key (tests).</summary>
    internal GameAction? CapturingAction => _capture.Action;

    /// <summary>
    /// Gives one frame of input to a waiting Controls row. While it returns <see langword="true"/> the frame is the
    /// row's: nothing else may read it, Escape included. A left click on Reset, Done or the close cross is not a key:
    /// it stops the wait and returns <see langword="false"/>, so the click acts.
    /// </summary>
    internal bool PollKeyCapture(in KeyboardSnapshot keyboard, in MouseSnapshot mouse, UiSettings settings, Vector2 pointer, int viewportWidth, int viewportHeight, bool inWorld)
    {
        if (!this.IsCapturingKey)
        {
            return false;
        }

        if (mouse.IsButtonPressed(MouseButton.Left) && this.HitsControlsButton(pointer, viewportWidth, viewportHeight, inWorld))
        {
            _capture.Cancel();
            return false;
        }

        if (_capture.Update(in keyboard, in mouse, settings.Keys))
        {
            SaveKeys(settings);
        }

        return true;
    }

    private bool HitsControlsButton(Vector2 pointer, int viewportWidth, int viewportHeight, bool inWorld)
    {
        (float ox, float oy, float w, _) = this.ComputeFrame(viewportWidth, viewportHeight);
        return GetControlsResetRect(ox, oy).Contains(pointer) ||
            GetDoneButtonRect(ox, oy, w, SettingsPage.Controls).Contains(pointer) ||
            (inWorld && this.CloseRect(viewportWidth, viewportHeight, isSingleplayer: false).Contains(pointer));
    }

    /// <summary>Gets whether the first-time singleplayer Allow Cheats confirmation dialog is open (tests).</summary>
    internal bool IsConfirmingLocalCheats => _cheatsConfirmDialog.IsOpen;

    /// <summary>Selects the Game Menu, Options, Controls, Audio, Mods, or Account page.</summary>
    /// <param name="page">Target settings page.</param>
    public void SelectTab(SettingsPage page)
    {
        _cheatsConfirmDialog.Dismiss();
        _capture.Cancel();
        SettingsPage selected = page is >= SettingsPage.Menu and <= SettingsPage.Account ? page : SettingsPage.Menu;
        if (selected != _page)
        {
            this.AccountForm.Clear();
            _mods.Rewind();
        }

        _page = selected;
    }

    /// <summary>Returns from Options, Controls, Audio, or Mods back to Game Menu; returns <see langword="false"/> on Game Menu.</summary>
    public bool HandleEscape()
    {
        if (_cheatsConfirmDialog.IsOpen)
        {
            _cheatsConfirmDialog.Dismiss();
            return true;
        }

        if (_page != SettingsPage.Menu)
        {
            this.AccountForm.Clear();
            _capture.Cancel();
            _page = SettingsPage.Menu;
            return true;
        }

        return false;
    }

    /// <summary>Routes mouse-wheel scroll input when on a scrollable sub-page (ADR-071).</summary>
    public bool HandleScroll(int wheelDelta, Vector2 mousePos, int viewportWidth, int viewportHeight, bool isSingleplayer = false)
    {
        if (_page != SettingsPage.Mods || wheelDelta == 0)
        {
            return false;
        }

        (float ox, float oy, _, _) = this.ComputeFrame(viewportWidth, viewportHeight, isSingleplayer);
        return _mods.HandleScroll(wheelDelta, mousePos, this.ModState, ox, oy);
    }

    public bool ContainsPoint(Vector2 mousePos, int viewportWidth, int viewportHeight, bool isSingleplayer = false)
    {
        if (_cheatsConfirmDialog.IsOpen && _page == SettingsPage.Options && isSingleplayer)
        {
            return true;
        }

        (float ox, float oy, float w, float h) = this.ComputeFrame(viewportWidth, viewportHeight, isSingleplayer);
        return mousePos.X >= ox && mousePos.X <= ox + w && mousePos.Y >= oy && mousePos.Y <= oy + h;
    }

    /// <summary>Gets the keyboard stops of the Options, Audio or Controls page: each row, then Done.</summary>
    internal int FocusCount => _page switch
    {
        SettingsPage.Options => SettingsOptionsPage.OptionCount + 1,
        SettingsPage.Audio => SettingsAudioPage.AudioOptionCount + 1,
        SettingsPage.Controls => KeyBindings.ActionCount + 2,
        SettingsPage.Menu or SettingsPage.Mods or SettingsPage.Account or _ => 0,
    };

    /// <summary>Gets the rectangle of keyboard stop <paramref name="index"/> outside a world.</summary>
    internal RectangleF FocusRect(int index, int viewportWidth, int viewportHeight)
    {
        (float ox, float oy, float w, _) = this.ComputeFrame(viewportWidth, viewportHeight);
        if (index >= this.FocusCount - 1)
        {
            return GetDoneButtonRect(ox, oy, w, _page);
        }

        if (_page == SettingsPage.Options)
        {
            return GetDisplayOptionRect(ox, oy, index);
        }

        if (_page != SettingsPage.Controls)
        {
            return GetOptionButtonRect(ox, oy, index / 2, index % 2);
        }

        return index < KeyBindings.ActionCount ? GetControlRowRect(ox, oy, (GameAction)index) : GetControlsResetRect(ox, oy);
    }

    /// <summary>Gets whether keyboard stop <paramref name="index"/> is a volume slider.</summary>
    internal bool IsSliderStop(int index) => _page == SettingsPage.Audio && index is >= 0 and < SettingsAudioPage.AudioSliderCount;

    internal bool StepAudioSlider(int sliderIndex, int step, UiSettings settings) =>
        _page == SettingsPage.Audio && SettingsAudioPage.StepSlider(sliderIndex, step, settings);

    internal int HitAudioSlider(Vector2 mousePos, int viewportWidth, int viewportHeight)
    {
        if (_page != SettingsPage.Audio)
        {
            return -1;
        }

        (float ox, float oy, _, _) = this.ComputeFrame(viewportWidth, viewportHeight);
        return SettingsAudioPage.HitSlider(mousePos, ox, oy);
    }

    internal bool UpdateAudioSlider(int sliderIndex, Vector2 mousePos, UiSettings settings, int viewportWidth, int viewportHeight)
    {
        ArgumentNullException.ThrowIfNull(settings);
        if (_page != SettingsPage.Audio)
        {
            return false;
        }

        (float ox, float oy, _, _) = this.ComputeFrame(viewportWidth, viewportHeight);
        return SettingsAudioPage.UpdateSlider(sliderIndex, mousePos, settings, ox, oy);
    }

    public SettingsModalAction HandleClick(
        Vector2 mousePos,
        UiSettings settings,
        int viewportWidth,
        int viewportHeight,
        SettingsModalContext context)
    {
        ArgumentNullException.ThrowIfNull(settings);
        if (_cheatsConfirmDialog.IsOpen && _page == SettingsPage.Options && context.IsSingleplayer)
        {
            return _cheatsConfirmDialog.HandleClick(mousePos, viewportWidth, viewportHeight);
        }

        (float ox, float oy, float w, _) = this.ComputeFrame(viewportWidth, viewportHeight, context.IsSingleplayer);

        bool close = context.InWorld && this.CloseRect(viewportWidth, viewportHeight, context.IsSingleplayer).Contains(mousePos);
        if (_page == SettingsPage.Menu)
        {
            return close ? SettingsModalAction.Resume : this.HandleMenuClick(mousePos, settings, ox, oy, context.IsSingleplayer);
        }

        // The cross of a page does what Done does.
        if (close || GetDoneButtonRect(ox, oy, w, _page, context.IsSingleplayer).Contains(mousePos))
        {
            return this.CloseSubPage();
        }

        return _page switch
        {
            SettingsPage.Options => SettingsOptionsPage.HandleClick(mousePos, settings, ox, oy, context, _cheatsConfirmDialog),
            SettingsPage.Audio => SettingsAudioPage.HandleClick(mousePos, settings, ox, oy, this.AudioDevices),
            SettingsPage.Mods => _mods.HandleClick(mousePos, this.ModState, ox, oy),
            SettingsPage.Account => this.HandleAccountClick(mousePos, ox, oy),
            SettingsPage.Controls => this.HandleControlsClick(mousePos, settings, ox, oy),
            SettingsPage.Menu or _ => SettingsModalAction.None,
        };
    }

    /// <summary>Gives this frame's keys, and the pointer on the scrollbars, to the Mods page.</summary>
    internal SettingsModalAction UpdateModsPage(
        in KeyboardSnapshot keyboard, Vector2 pointer, bool leftPressed, bool leftDown, int viewportWidth, int viewportHeight, bool isSingleplayer)
    {
        if (_page != SettingsPage.Mods)
        {
            return SettingsModalAction.None;
        }

        (float ox, float oy, _, _) = this.ComputeFrame(viewportWidth, viewportHeight, isSingleplayer);
        return _mods.Update(in keyboard, pointer, leftPressed, leftDown, this.ModState, ox, oy) switch
        {
            ModsPageRequest.Close => this.CloseSubPage(),
            ModsPageRequest.Changed => SettingsModalAction.SettingChanged,
            ModsPageRequest.None or _ => SettingsModalAction.None,
        };
    }

    // Done, or the cross: back to the Game Menu, saying whether the pack choices need writing.
    private SettingsModalAction CloseSubPage()
    {
        _capture.Cancel();
        bool modsDirty = _page == SettingsPage.Mods && this.ModState.IsDirty;
        this.AccountForm.Clear();
        _page = SettingsPage.Menu;
        if (modsDirty)
        {
            this.ModState.MarkSaved();
            return SettingsModalAction.ModsChanged;
        }

        return SettingsModalAction.SettingChanged;
    }

    public SettingsModalAction HandleClick(
        Vector2 mousePos,
        UiSettings settings,
        int viewportWidth,
        int viewportHeight,
        bool isSingleplayer = false,
        bool localCheatsEnabled = false,
        bool localCheatsUsed = false) =>
        this.HandleClick(mousePos, settings, viewportWidth, viewportHeight, new SettingsModalContext(isSingleplayer, localCheatsEnabled, localCheatsUsed));

    public void DrawSkin(
        SpriteBatch spriteBatch,
        NineSliceUiSkin skin,
        UiSettings settings,
        int viewportWidth,
        int viewportHeight,
        Vector2? mouseScreenPos,
        bool isSingleplayer = false,
        bool localCheatsEnabled = false) =>
        this.DrawSkin(spriteBatch, skin, settings, viewportWidth, viewportHeight, mouseScreenPos, new SettingsModalContext(isSingleplayer, localCheatsEnabled));

    public void DrawSkin(
        SpriteBatch spriteBatch,
        NineSliceUiSkin skin,
        UiSettings settings,
        int viewportWidth,
        int viewportHeight,
        Vector2? mouseScreenPos,
        SettingsModalContext context,
        ModPackIconCache? modIconCache = null,
        IGraphicsDevice? device = null)
    {
        ArgumentNullException.ThrowIfNull(spriteBatch);
        ArgumentNullException.ThrowIfNull(skin);
        ArgumentNullException.ThrowIfNull(settings);

        if (_cheatsConfirmDialog.IsOpen && _page == SettingsPage.Options && context.IsSingleplayer)
        {
            LocalCheatsConfirmDialog.DrawSkin(spriteBatch, skin, viewportWidth, viewportHeight, mouseScreenPos);
            return;
        }

        (float ox, float oy, float w, float h) = this.ComputeFrame(viewportWidth, viewportHeight, context.IsSingleplayer);
        if (context.InWorld)
        {
            RectangleF window = new(ox, oy, w, h);
            RectangleF closeRect = UiWindowFrame.CloseRect(in window);
            UiWindowFrame.Draw(spriteBatch, skin, in window, UiButton.Resolve(in closeRect, mouseScreenPos, pointerDown: false));
            UiWindowFrame.DrawCloseCross(spriteBatch, skin, in window);
            skin.Flat = true;
        }

        if (_page == SettingsPage.Menu)
        {
            this.DrawMenuSkin(spriteBatch, skin, ox, oy, mouseScreenPos, context.IsSingleplayer);
            skin.Flat = false;
            return;
        }

        if (_page == SettingsPage.Audio)
        {
            SettingsAudioPage.DrawSkin(spriteBatch, skin, settings, ox, oy, mouseScreenPos);
        }
        else if (_page == SettingsPage.Options)
        {
            SettingsOptionsPage.DrawSkin(spriteBatch, skin, settings, ox, oy, mouseScreenPos, context);
        }
        else if (_page == SettingsPage.Mods)
        {
            _mods.DrawSkin(spriteBatch, skin, this.ModState, ox, oy, mouseScreenPos, modIconCache, device);
        }
        else if (_page == SettingsPage.Account)
        {
            this.AccountForm.DrawSkin(spriteBatch, skin, ox, oy, mouseScreenPos);
        }
        else
        {
            SettingsControlsPage.DrawSkin(spriteBatch, skin, _capture, ox, oy, mouseScreenPos);
        }

        RectangleF doneRect = GetDoneButtonRect(ox, oy, w, _page, context.IsSingleplayer);
        bool hoverDone = mouseScreenPos.HasValue && doneRect.Contains(mouseScreenPos.Value);
        // On the Account page the password change is the one primary action.
        if (_page == SettingsPage.Account)
        {
            DrawNeutralMenuButton(spriteBatch, skin, doneRect, mouseScreenPos);
        }
        else
        {
            skin.DrawButton(
                spriteBatch,
                in doneRect,
                hoverDone ? UiPalette.ConfirmHoverFill : UiPalette.ConfirmFill,
                UiPalette.ConfirmBorder);
        }

        skin.Flat = false;
    }

    internal RectangleF CloseRect(int viewportWidth, int viewportHeight, bool isSingleplayer)
    {
        (float ox, float oy, float w, float h) = this.ComputeFrame(viewportWidth, viewportHeight, isSingleplayer);
        return UiWindowFrame.CloseRect(new RectangleF(ox, oy, w, h));
    }

    /// <summary>Draws procedural vector geometry overlays (mod pack emblems and badges) when needed.</summary>
    public void DrawGeometry(
        GeometryBatch geometry,
        BitmapFont font,
        int viewportWidth,
        int viewportHeight,
        Vector2? mouseScreenPos,
        SettingsModalContext context,
        ModPackIconCache? modIconCache = null,
        IGraphicsDevice? device = null)
    {
        ArgumentNullException.ThrowIfNull(geometry);
        ArgumentNullException.ThrowIfNull(font);

        if (_page == SettingsPage.Account)
        {
            this.AccountForm.DrawGeometry(geometry, font);
            return;
        }

        if (_page != SettingsPage.Mods)
        {
            return;
        }

        (float ox, float oy, float w, _) = this.ComputeFrame(viewportWidth, viewportHeight, context.IsSingleplayer);
        float time = (float)this.Clock();
        _mods.DrawGeometry(geometry, font, this.ModState, ox, oy, mouseScreenPos, time, modIconCache, device);
        if (_mods.FocusedButton == SettingsModsPage.NoButton)
        {
            return;
        }

        RectangleF focused = _mods.FocusedButton == SettingsModsPage.DoneStop
            ? GetDoneButtonRect(ox, oy, w, _page, context.IsSingleplayer)
            : this.CloseRect(viewportWidth, viewportHeight, context.IsSingleplayer);
        MenuButton.DrawFocusRing(geometry, in focused, time);
    }

    public void DrawText(
        SpriteBatch spriteBatch,
        BitmapFont font,
        UiSettings settings,
        int viewportWidth,
        int viewportHeight,
        bool isSingleplayer = false,
        bool showTitle = true,
        bool localCheatsEnabled = false) =>
        this.DrawText(spriteBatch, font, settings, viewportWidth, viewportHeight, new SettingsModalContext(isSingleplayer, localCheatsEnabled), showTitle);

    public void DrawText(
        SpriteBatch spriteBatch,
        BitmapFont font,
        UiSettings settings,
        int viewportWidth,
        int viewportHeight,
        SettingsModalContext context,
        bool showTitle = true)
    {
        ArgumentNullException.ThrowIfNull(spriteBatch);
        ArgumentNullException.ThrowIfNull(font);
        ArgumentNullException.ThrowIfNull(settings);

        ColorRgba black = UiPalette.TextOutline;
        if (_cheatsConfirmDialog.IsOpen && _page == SettingsPage.Options && context.IsSingleplayer)
        {
            LocalCheatsConfirmDialog.DrawText(spriteBatch, font, viewportWidth, viewportHeight);
            return;
        }

        (float ox, float oy, float w, _) = this.ComputeFrame(viewportWidth, viewportHeight, context.IsSingleplayer);

        if (showTitle)
        {
            string headingKey = _page switch
            {
                SettingsPage.Options => "settings.title",
                SettingsPage.Controls => "settings.controls_title",
                SettingsPage.Audio => "settings.audio_title",
                SettingsPage.Mods => "settings.mods_title",
                SettingsPage.Account => "account.title",
                SettingsPage.Menu or _ => "settings.game_menu",
            };
            if (context.InWorld)
            {
                UiWindowFrame.DrawTitle(spriteBatch, font, GameText.Get(headingKey), ox + 16f, oy, w - 64f);
            }
            else
            {
                RectangleF titleBand = new(ox + 10f, oy + 6f, w - 20f, 32f);
                float titleScale = _page == SettingsPage.Menu ? 1.25f : 1.15f;
                NineSliceUiSkin.DrawCenteredText(spriteBatch, font, GameText.Get(headingKey), in titleBand, UiPalette.TextWarm, black, titleScale);
            }
        }

        if (_page == SettingsPage.Menu)
        {
            this.DrawMenuText(spriteBatch, font, ox, oy, context, black);
            return;
        }

        if (_page == SettingsPage.Audio)
        {
            SettingsAudioPage.DrawText(spriteBatch, font, settings, ox, oy, black);
        }
        else if (_page == SettingsPage.Options)
        {
            SettingsOptionsPage.DrawText(spriteBatch, font, settings, ox, oy, context, black);
        }
        else if (_page == SettingsPage.Mods)
        {
            _mods.DrawText(spriteBatch, font, this.ModState, ox, oy);
        }
        else if (_page == SettingsPage.Account)
        {
            this.AccountForm.DrawText(spriteBatch, font, ox, oy);
        }
        else
        {
            _controls.DrawText(spriteBatch, font, _capture, settings.Keys, ox, oy, black);
        }

        NineSliceUiSkin.DrawCenteredText(spriteBatch, font, GameText.Get("settings.done"), GetDoneButtonRect(ox, oy, w, _page, context.IsSingleplayer), UiPalette.TextPrimary, black, 1f);
    }

    // The page keeps its request for the scene to take (SettingsAccountForm.TryTakeRequest), so no action comes of the click.
    private SettingsModalAction HandleAccountClick(Vector2 mousePos, float ox, float oy)
    {
        _ = this.AccountForm.HandleClick(mousePos, ox, oy);
        return SettingsModalAction.None;
    }

    private SettingsModalAction HandleControlsClick(Vector2 mousePos, UiSettings settings, float ox, float oy)
    {
        if (GetControlsResetRect(ox, oy).Contains(mousePos))
        {
            _capture.Cancel();
            settings.Keys.Reset();
            SaveKeys(settings);
            return SettingsModalAction.SettingChanged;
        }

        for (int i = 0; i < KeyBindings.ActionCount; i++)
        {
            if (GetControlRowRect(ox, oy, (GameAction)i).Contains(mousePos))
            {
                _capture.Begin((GameAction)i);
                break;
            }
        }

        return SettingsModalAction.None;
    }

    private static void SaveKeys(UiSettings settings)
    {
        settings.Save();
        GameText.UseKeys(settings.Keys);
    }

    internal static RectangleF GetMenuBackToGameRectForTesting(int viewportWidth, int viewportHeight)
    {
        (float ox, float oy, _, _) = Frame(SettingsPage.Menu, viewportWidth, viewportHeight);
        return GetMenuBackToGameRect(ox, oy);
    }

    internal static RectangleF GetMenuOptionsRectForTesting(int viewportWidth, int viewportHeight)
    {
        (float ox, float oy, _, _) = Frame(SettingsPage.Menu, viewportWidth, viewportHeight);
        return GetMenuOptionsRect(ox, oy);
    }

    internal static RectangleF GetMenuControlsRectForTesting(int viewportWidth, int viewportHeight)
    {
        (float ox, float oy, _, _) = Frame(SettingsPage.Menu, viewportWidth, viewportHeight);
        return GetMenuControlsRect(ox, oy);
    }

    internal static RectangleF GetMenuAudioRectForTesting(int viewportWidth, int viewportHeight)
    {
        (float ox, float oy, _, _) = Frame(SettingsPage.Menu, viewportWidth, viewportHeight);
        return GetMenuAudioRect(ox, oy);
    }

    internal static RectangleF GetMenuLanguageRectForTesting(int viewportWidth, int viewportHeight)
    {
        (float ox, float oy, _, _) = Frame(SettingsPage.Menu, viewportWidth, viewportHeight);
        return GetMenuLanguageRect(ox, oy);
    }

    /// <summary>Gets the Audio page row <paramref name="index"/> rectangle (tests).</summary>
    internal static RectangleF GetAudioRowRectForTesting(int viewportWidth, int viewportHeight, int index)
    {
        (float ox, float oy) = OriginFor(OptionsPanelW, OptionsPanelH, viewportWidth, viewportHeight);
        return GetOptionButtonRect(ox, oy, index / 2, index % 2);
    }

    internal static RectangleF GetMenuReturnToTitleRectForTesting(int viewportWidth, int viewportHeight)
    {
        (float ox, float oy, _, _) = Frame(SettingsPage.Menu, viewportWidth, viewportHeight);
        return GetMenuReturnToTitleRect(ox, oy);
    }

    internal static RectangleF GetMenuSignOutRectForTesting(int viewportWidth, int viewportHeight)
    {
        (float ox, float oy, _, _) = Frame(SettingsPage.Menu, viewportWidth, viewportHeight);
        return GetMenuSignOutRect(ox, oy);
    }

    internal static RectangleF GetMenuAccountRectForTesting(int viewportWidth, int viewportHeight)
    {
        (float ox, float oy, _, _) = Frame(SettingsPage.Menu, viewportWidth, viewportHeight);
        return GetMenuAccountRect(ox, oy);
    }

    internal static RectangleF GetMenuModsRectForTesting(int viewportWidth, int viewportHeight)
    {
        (float ox, float oy, _, _) = Frame(SettingsPage.Menu, viewportWidth, viewportHeight);
        return GetMenuModsRect(ox, oy);
    }

    internal static RectangleF GetModsDoneButtonRectForTesting(int viewportWidth, int viewportHeight)
    {
        (float ox, float oy) = OriginFor(ModsPanelW, ModsPanelH, viewportWidth, viewportHeight);
        return GetDoneButtonRect(ox, oy, ModsPanelW, SettingsPage.Mods);
    }

    internal static RectangleF GetDoneButtonRectForTesting(int viewportWidth, int viewportHeight, bool controlsPage, bool isSingleplayer = false)
    {
        float w = controlsPage ? ControlsPanelW : OptionsPanelW;
        float h = controlsPage ? ControlsPanelH : (isSingleplayer ? DisplaySingleplayerPanelH : DisplayPanelH);
        (float ox, float oy) = OriginFor(w, h, viewportWidth, viewportHeight);
        return GetDoneButtonRect(ox, oy, w, controlsPage ? SettingsPage.Controls : SettingsPage.Options, isSingleplayer);
    }

    internal static RectangleF GetLocalCheatsButtonRectForTesting(int viewportWidth, int viewportHeight)
    {
        (float ox, float oy) = OriginFor(OptionsPanelW, DisplaySingleplayerPanelH, viewportWidth, viewportHeight);
        return GetLocalCheatsButtonRect(ox, oy);
    }

    internal static RectangleF GetCheatsConfirmAcceptRectForTesting(int viewportWidth, int viewportHeight)
    {
        RectangleF dialog = GetCheatsConfirmDialogRect(viewportWidth, viewportHeight);
        return GetCheatsConfirmAcceptRect(in dialog);
    }

    internal static RectangleF GetCheatsConfirmCancelRectForTesting(int viewportWidth, int viewportHeight)
    {
        RectangleF dialog = GetCheatsConfirmDialogRect(viewportWidth, viewportHeight);
        return GetCheatsConfirmCancelRect(in dialog);
    }

    private (float Ox, float Oy, float Width, float Height) ComputeFrame(int viewportWidth, int viewportHeight, bool isSingleplayer = false) =>
        Frame(_page, viewportWidth, viewportHeight, isSingleplayer);

    private SettingsModalAction HandleMenuClick(Vector2 mousePos, UiSettings settings, float ox, float oy, bool isSingleplayer)
    {
        if (GetMenuBackToGameRect(ox, oy).Contains(mousePos))
        {
            return SettingsModalAction.Resume;
        }

        if (GetMenuOptionsRect(ox, oy).Contains(mousePos))
        {
            _page = SettingsPage.Options;
            return SettingsModalAction.SettingChanged;
        }

        if (GetMenuControlsRect(ox, oy).Contains(mousePos))
        {
            _page = SettingsPage.Controls;
            return SettingsModalAction.SettingChanged;
        }

        if (GetMenuAudioRect(ox, oy).Contains(mousePos))
        {
            _page = SettingsPage.Audio;
            return SettingsModalAction.SettingChanged;
        }

        if (GetMenuLanguageRect(ox, oy).Contains(mousePos))
        {
            SettingsOptionsPage.CycleLanguage(settings);
            settings.Save();
            return SettingsModalAction.SettingChanged;
        }

        if (this.CanLeaveRun && GetMenuLeaveRunRect(ox, oy).Contains(mousePos))
        {
            return _leaveRun.Press(this.Clock()) ? SettingsModalAction.LeaveRun : SettingsModalAction.None;
        }

        if (GetMenuModsRect(ox, oy, this.CanLeaveRun).Contains(mousePos))
        {
            _mods.Rewind();
            _page = SettingsPage.Mods;
            return SettingsModalAction.SettingChanged;
        }

        if (GetMenuReturnToTitleRect(ox, oy).Contains(mousePos))
        {
            return SettingsModalAction.ReturnToTitle;
        }

        if (!isSingleplayer && GetMenuAccountRect(ox, oy).Contains(mousePos))
        {
            this.AccountForm.Clear();
            _page = SettingsPage.Account;
            return SettingsModalAction.SettingChanged;
        }

        if (!isSingleplayer && GetMenuSignOutRect(ox, oy).Contains(mousePos))
        {
            return SettingsModalAction.SignOut;
        }

        return SettingsModalAction.None;
    }

    private void DrawMenuSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, float ox, float oy, Vector2? mouseScreenPos, bool isSingleplayer)
    {
        RectangleF backBtn = GetMenuBackToGameRect(ox, oy);
        bool backHover = mouseScreenPos.HasValue && backBtn.Contains(mouseScreenPos.Value);
        skin.DrawButton(
            spriteBatch,
            in backBtn,
            backHover ? UiPalette.ConfirmHoverFill : UiPalette.ConfirmFill,
            UiPalette.ConfirmBorder);

        DrawNeutralMenuButton(spriteBatch, skin, GetMenuOptionsRect(ox, oy), mouseScreenPos);
        DrawNeutralMenuButton(spriteBatch, skin, GetMenuAudioRect(ox, oy), mouseScreenPos);
        DrawNeutralMenuButton(spriteBatch, skin, GetMenuControlsRect(ox, oy), mouseScreenPos);
        DrawNeutralMenuButton(spriteBatch, skin, GetMenuLanguageRect(ox, oy), mouseScreenPos);
        DrawNeutralMenuButton(spriteBatch, skin, GetMenuModsRect(ox, oy, this.CanLeaveRun), mouseScreenPos);
        if (this.CanLeaveRun)
        {
            DrawNeutralMenuButton(spriteBatch, skin, GetMenuLeaveRunRect(ox, oy), mouseScreenPos);
        }

        DrawNeutralMenuButton(spriteBatch, skin, GetMenuReturnToTitleRect(ox, oy), mouseScreenPos);
        if (!isSingleplayer)
        {
            DrawNeutralMenuButton(spriteBatch, skin, GetMenuAccountRect(ox, oy), mouseScreenPos);
            DrawNeutralMenuButton(spriteBatch, skin, GetMenuSignOutRect(ox, oy), mouseScreenPos);
        }
    }

    private void DrawMenuText(SpriteBatch spriteBatch, BitmapFont font, float ox, float oy, SettingsModalContext context, ColorRgba black)
    {
        DrawCenteredMenuLabel(spriteBatch, font, GameText.Get("settings.back_to_game"), GetMenuBackToGameRect(ox, oy), black);
        DrawCenteredMenuLabel(spriteBatch, font, GameText.Get("menu.options"), GetMenuOptionsRect(ox, oy), black);
        DrawCenteredMenuLabel(spriteBatch, font, GameText.Get("options.music_sounds"), GetMenuAudioRect(ox, oy), black);
        DrawCenteredMenuLabel(spriteBatch, font, GameText.Get("options.controls"), GetMenuControlsRect(ox, oy), black);
        string langText = _languageButtonText.Format("settings.language_button", new TextArg("name", GameText.Current.Locale.NativeName));
        DrawCenteredMenuLabel(spriteBatch, font, langText, GetMenuLanguageRect(ox, oy), black);
        DrawCenteredMenuLabel(spriteBatch, font, GameText.Get("options.mods"), GetMenuModsRect(ox, oy, this.CanLeaveRun), black);
        if (this.CanLeaveRun)
        {
            string leave = GameText.Get(_leaveRun.IsAsking(this.Clock()) ? "settings.leave_run_confirm" : "settings.leave_run");
            DrawCenteredMenuLabel(spriteBatch, font, leave, GetMenuLeaveRunRect(ox, oy), black);
        }

        DrawCenteredMenuLabel(spriteBatch, font, GameText.Get(context.IsSingleplayer ? "settings.save_and_quit" : "settings.return_to_title"), GetMenuReturnToTitleRect(ox, oy), black);
        if (!context.IsSingleplayer)
        {
            DrawCenteredMenuLabel(spriteBatch, font, GameText.Get("settings.account"), GetMenuAccountRect(ox, oy), black);
            DrawCenteredMenuLabel(spriteBatch, font, GameText.Get("settings.sign_out"), GetMenuSignOutRect(ox, oy), black);
        }
    }

    private static void DrawNeutralMenuButton(SpriteBatch spriteBatch, NineSliceUiSkin skin, RectangleF rect, Vector2? mouseScreenPos)
    {
        bool hover = mouseScreenPos.HasValue && rect.Contains(mouseScreenPos.Value);
        skin.DrawButton(
            spriteBatch,
            in rect,
            hover ? UiPalette.SlotHoverFill : UiPalette.CardFill,
            hover ? UiPalette.BorderActive : UiPalette.BorderOuter);
    }

    private static void DrawCenteredMenuLabel(SpriteBatch spriteBatch, BitmapFont font, string text, RectangleF rect, ColorRgba outline) =>
        NineSliceUiSkin.DrawCenteredTruncatedText(spriteBatch, font, text, in rect, rect.Width - 16f, UiPalette.TextPrimary, outline, 1f);
}
