// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Singleplayer;
using Carbon.Desktop.Ui.Menu.Widgets;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.Windowing.Input;
using Silk.NET.Input;

namespace Carbon.Desktop.Scenes;

/// <summary>The notice that a local world was not saved, with where the end of its host's output is.</summary>
internal sealed class UnsavedWorldDialog
{
    private const float LineHeight = 28f;
    private const float Padding = 24f;

    private readonly MenuButton _ok = new(GameText.Get("login.world_unsaved_ok"), MenuButtonStyle.Primary) { IsFocused = true };
    private readonly string[] _lines;
    private RectangleF _card;

    public UnsavedWorldDialog(LocalWorldStop stop)
    {
        string reason = GameText.Get(stop.Save == LocalWorldSave.Killed ? "login.world_unsaved_killed" : "login.world_unsaved_failed");
        _lines = stop.OutputPath is { } path
            ?
            [
                reason,
                GameText.Get("login.world_unsaved_risk"),
                GameText.Get("login.world_unsaved_file"),
                Path.GetDirectoryName(path) ?? string.Empty,
                Path.GetFileName(path),
            ]
            : [reason, GameText.Get("login.world_unsaved_risk")];
    }

    /// <summary>Gets the sentences shown under the title (tests).</summary>
    internal ReadOnlySpan<string> Lines => _lines;

    /// <summary>Gets where the dismiss button sits, in canvas units (tests click it).</summary>
    internal RectangleF OkBounds => _ok.Bounds;

    /// <summary>Places the window for the canvas and returns it.</summary>
    public RectangleF Layout(int width, int height)
    {
        const float buttonWidth = 220f;
        const float buttonHeight = 44f;
        float cardWidth = MathF.Min(860f, width - 32f);
        float cardHeight = (Padding * 3f) + (LineHeight * (_lines.Length + 1)) + buttonHeight;
        _card = new RectangleF(MathF.Floor((width - cardWidth) * 0.5f), MathF.Floor((height - cardHeight) * 0.6f), cardWidth, cardHeight);
        _ok.Bounds = new RectangleF(MathF.Floor((width - buttonWidth) * 0.5f), _card.Bottom - Padding - buttonHeight, buttonWidth, buttonHeight);
        return _card;
    }

    /// <summary>Takes this frame's input and returns whether the player dismissed the notice.</summary>
    public bool Update(in KeyboardSnapshot keyboard, Vector2 pointer, bool leftDown, bool leftPressed, float dt)
    {
        bool clicked = _ok.Update(pointer, leftDown, leftPressed, dt);
        return clicked || keyboard.IsKeyPressed(Key.Escape) || keyboard.IsKeyPressed(Key.Enter) || keyboard.IsKeyPressed(Key.KeypadEnter);
    }

    public void DrawSkins(SpriteBatch spriteBatch, NineSliceUiSkin skin)
    {
        UiWindowFrame.DrawDialog(spriteBatch, skin, in _card);
        _ok.DrawSkin(spriteBatch, skin);
    }

    public void DrawTexts(SpriteBatch spriteBatch, BitmapFont font)
    {
        RectangleF line = new(_card.X + Padding, _card.Y + Padding, _card.Width - (Padding * 2f), LineHeight);
        NineSliceUiSkin.DrawCenteredText(spriteBatch, font, GameText.Get("login.world_unsaved_title"), in line, UiPalette.DangerText, UiPalette.TextOutline, 1.15f);
        for (int i = 0; i < _lines.Length; i++)
        {
            line = new RectangleF(line.X, line.Y + LineHeight, line.Width, LineHeight);
            NineSliceUiSkin.DrawCenteredTruncatedText(spriteBatch, font, _lines[i], in line, line.Width, UiPalette.TextPrimary, UiPalette.TextOutline);
        }

        _ok.DrawText(spriteBatch, font);
    }
}
