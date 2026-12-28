// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Hud.Windows;
using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Singleplayer;
using Carbon.Desktop.Hud.Rift;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Settings;

/// <summary>The Game Menu over a world: back to the game, the other pages, the language and the ways out.</summary>
/// <param name="store">Takes the language.</param>
/// <param name="clock">Times the question before a run is left.</param>
/// <param name="open">Shows another page of the window.</param>
internal sealed class SettingsGameMenuPage(UiSettingsStore store, Func<double> clock, Action<SettingsPage> open) : SettingsPageView
{
    private const int EntryCount = (int)SettingsMenuEntry.SignOut + 1;

    private readonly CachedText _languageText = new();
    private readonly LeaveConfirm _leaveRun = new();
    private readonly SettingsConfirmDialog _openLan = new(
        new SettingsQuestionKeys(
            "settings.lan_confirm_title", "settings.lan_confirm_body", "settings.lan_confirm_accept", "settings.cheats_confirm_cancel"),
        SettingsModalAction.OpenLan);

    /// <summary>Gets or sets whether a tower or rift run can be left from here.</summary>
    public bool CanLeaveRun { get; set; }

    public override SettingsPage Id => SettingsPage.Menu;

    public override string HeadingKey => "settings.game_menu";

    public override bool HasDone => false;

    public override float TitleScale => 1.25f;

    public override bool IsAsking => this.Context.IsOwnWorld && _openLan.IsOpen;

    public override SettingsModalAction AnswerQuestion(Vector2 point, int viewportWidth, int viewportHeight) =>
        _openLan.HandleClick(point, viewportWidth, viewportHeight);

    public override bool DismissQuestion()
    {
        bool stood = _openLan.IsOpen;
        _openLan.Dismiss();
        return stood;
    }

    public override void DrawQuestion(SpriteBatch spriteBatch, NineSliceUiSkin skin, BitmapFont font, int viewportWidth, int viewportHeight, Vector2? mouse) =>
        _openLan.Draw(spriteBatch, skin, font, viewportWidth, viewportHeight, mouse, clock(), store.Settings.Display.ReduceMotion);

    public override void Leave() => _openLan.Dismiss();

    public override void CollectStops(HudFocusTargets targets, float ox, float oy)
    {
        for (int i = 0; i < EntryCount; i++)
        {
            if (this.TryGet((SettingsMenuEntry)i, ox, oy, out RectangleF rect))
            {
                targets.Add(rect);
            }
        }
    }

    public override SettingsModalAction Click(Vector2 point, float ox, float oy)
    {
        for (int i = 0; i < EntryCount; i++)
        {
            if (this.TryGet((SettingsMenuEntry)i, ox, oy, out RectangleF rect) && rect.Contains(point))
            {
                return this.Press((SettingsMenuEntry)i);
            }
        }

        return SettingsModalAction.None;
    }

    public override void DrawSkin(in SettingsSkinPass pass, float ox, float oy)
    {
        for (int i = 0; i < EntryCount; i++)
        {
            SettingsMenuEntry entry = (SettingsMenuEntry)i;
            if (!this.TryGet(entry, ox, oy, out RectangleF rect))
            {
                continue;
            }

            UiButtonKind kind = entry == SettingsMenuEntry.BackToGame ? UiButtonKind.Primary : UiButtonKind.Secondary;
            if (entry == SettingsMenuEntry.LeaveRun && _leaveRun.IsAsking(clock()))
            {
                kind = UiButtonKind.Danger;
            }

            UiButton.Draw(pass.SpriteBatch, pass.Skin, in rect, kind, UiButton.Resolve(in rect, pass.Mouse, pointerDown: false));
        }
    }

    public override void DrawText(SpriteBatch spriteBatch, BitmapFont font, float ox, float oy)
    {
        for (int i = 0; i < EntryCount; i++)
        {
            if (this.TryGet((SettingsMenuEntry)i, ox, oy, out RectangleF rect))
            {
                UiText.DrawCenteredTruncatedText(
                    spriteBatch, font, this.Label((SettingsMenuEntry)i), in rect, rect.Width - 16f, UiPalette.TextPrimary, UiPalette.TextOutline, 1f);
            }
        }
    }

    private bool TryGet(SettingsMenuEntry entry, float ox, float oy, out RectangleF rect)
    {
        rect = SettingsMenuLayout.Rect(entry, ox, oy, this.CanLeaveRun, this.Context.IsOwnWorld, this.Context.CanChangeHero);
        return SettingsMenuLayout.Shows(entry, this.CanLeaveRun, this.Context.IsOwnWorld, this.Context.CanChangeHero);
    }

    private SettingsModalAction Press(SettingsMenuEntry entry)
    {
        switch (entry)
        {
            case SettingsMenuEntry.BackToGame:
                return SettingsModalAction.Resume;
            case SettingsMenuEntry.Options:
                open(SettingsPage.Options);
                break;
            case SettingsMenuEntry.Audio:
                open(SettingsPage.Audio);
                break;
            case SettingsMenuEntry.Controls:
                open(SettingsPage.Controls);
                break;
            case SettingsMenuEntry.Language:
                SettingsDisplayRows.TakeNextLanguage(store);
                break;
            case SettingsMenuEntry.Mods:
                open(SettingsPage.Mods);
                break;
            case SettingsMenuEntry.LeaveRun:
                return _leaveRun.Press(clock()) ? SettingsModalAction.LeaveRun : SettingsModalAction.None;
            case SettingsMenuEntry.ReturnToTitle:
                return SettingsModalAction.ReturnToTitle;
            case SettingsMenuEntry.ChangeHero:
                return SettingsModalAction.ChangeHero;
            case SettingsMenuEntry.Lan:
                // A door that stands open, or moves, has its page; a shut one is asked about first.
                if (this.Context.Lan is { State: not LanDoorState.Closed })
                {
                    open(SettingsPage.Lan);
                }
                else
                {
                    _openLan.Open();
                }

                break;
            case SettingsMenuEntry.Account:
                open(SettingsPage.Account);
                break;
            case SettingsMenuEntry.SignOut:
            default:
                return SettingsModalAction.SignOut;
        }

        return SettingsModalAction.SettingChanged;
    }

    private string Label(SettingsMenuEntry entry) => entry switch
    {
        SettingsMenuEntry.BackToGame => GameText.Get("settings.back_to_game"),
        SettingsMenuEntry.Options => GameText.Get("menu.options"),
        SettingsMenuEntry.Audio => GameText.Get("options.music_sounds"),
        SettingsMenuEntry.Controls => GameText.Get("options.controls"),
        SettingsMenuEntry.Language => _languageText.Format("settings.language_button", new TextArg("name", GameText.Current.Locale.NativeName)),
        SettingsMenuEntry.Mods => GameText.Get("options.mods"),
        SettingsMenuEntry.LeaveRun => GameText.Get(_leaveRun.IsAsking(clock()) ? "settings.leave_run_confirm" : "settings.leave_run"),
        SettingsMenuEntry.ReturnToTitle => GameText.Get(this.Context.IsOwnWorld ? "settings.save_and_quit" : "settings.return_to_title"),
        SettingsMenuEntry.ChangeHero => GameText.Get("settings.change_hero"),
        SettingsMenuEntry.Account => GameText.Get("settings.account"),
        SettingsMenuEntry.Lan => GameText.Get(this.Context.Lan is { State: not LanDoorState.Closed } ? "settings.lan_menu_open" : "settings.lan_open"),
        SettingsMenuEntry.SignOut or _ => GameText.Get("settings.sign_out"),
    };
}
