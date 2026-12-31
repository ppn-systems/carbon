// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Menu.Browsing.Worlds;
using Carbon.Desktop.Ui.Menu.Widgets;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Scenes.Browsing.Worlds;

/// <summary>
/// One picker per rule of the draft, each with a sentence of what its value does. The texts are built again only when the
/// rules or the language changed.
/// </summary>
internal sealed class WorldRulesControls
{
    private const float PickerHeight = 38f;
    private const float Pitch = 82f;

    private readonly WorldDraft _draft;
    private readonly MenuPicker[] _pickers = new MenuPicker[Enum.GetValues<WorldRule>().Length];
    private readonly string[] _about;
    private Economy.Rules.WorldRules? _wordedRules;
    private int _wordedLanguage = -1;
    private string _note = string.Empty;
    private RectangleF _noteBox;

    public WorldRulesControls(WorldDraft draft)
    {
        _draft = draft;
        _about = new string[_pickers.Length];
        for (int i = 0; i < _pickers.Length; i++)
        {
            _pickers[i] = new MenuPicker(WorldRuleChoices.Count((WorldRule)i, draft.Rules, isNew: true));
        }
    }

    public int Count => _pickers.Length;

    public MenuPicker this[WorldRule rule] => _pickers[(int)rule];

    public void Layout(float x, float y, float width)
    {
        for (int i = 0; i < _pickers.Length; i++)
        {
            _pickers[i].Bounds = new RectangleF(x, y + (i * Pitch), width, PickerHeight);
        }

        _noteBox = new RectangleF(x, y + (_pickers.Length * Pitch), width, 24f);
    }

    /// <summary>Shows what the draft holds.</summary>
    public void Follow()
    {
        int language = GameText.Current.Version;
        if (_wordedLanguage == language && ReferenceEquals(_wordedRules, _draft.Rules))
        {
            return;
        }

        _wordedLanguage = language;
        _wordedRules = _draft.Rules;
        for (int i = 0; i < _pickers.Length; i++)
        {
            WorldRule rule = (WorldRule)i;
            MenuPicker picker = _pickers[i];
            picker.SetCount(WorldRuleChoices.Count(rule, _draft.Rules, !_draft.IsEdit));
            picker.IsEnabled = rule != WorldRule.Difficulty || _draft.CanChangeDifficulty;
            picker.Index = WorldRuleChoices.IndexOf(_draft.Rules, rule);
            picker.Text = WorldRuleWords.Choice(_draft.Rules, rule);
            picker.IndexText = picker.IsEnabled ? $"{picker.Index + 1}/{picker.Count}" : string.Empty;
            _about[i] = WorldRuleWords.About(_draft.Rules, rule);
        }

        _note = _draft.IsEdit ? GameText.Get("rules.next_start") : string.Empty;
    }

    /// <summary>Takes the pointer and, on the focused picker, a step of <paramref name="step"/>.</summary>
    public void Update(in MenuFrame frame, int step)
    {
        for (int i = 0; i < _pickers.Length; i++)
        {
            MenuPicker picker = _pickers[i];
            bool moved = picker.Update(frame.Pointer, frame.LeftDown, frame.LeftPressed, frame.Dt) != 0;
            if (moved || (picker.IsFocused && picker.Step(step)))
            {
                _draft.Rules = WorldRuleChoices.With(_draft.Rules, (WorldRule)i, picker.Index);
            }
        }

        this.Follow();
    }

    public void DrawSkins(SpriteBatch spriteBatch, NineSliceUiSkin skin)
    {
        foreach (MenuPicker picker in _pickers)
        {
            picker.DrawSkin(spriteBatch, skin);
        }
    }

    public void DrawGeometry(GeometryBatch geometry)
    {
        foreach (MenuPicker picker in _pickers)
        {
            picker.DrawOverlay(geometry);
        }
    }

    public void DrawTexts(SpriteBatch spriteBatch, BitmapFont font, BitmapFont captionFont)
    {
        for (int i = 0; i < _pickers.Length; i++)
        {
            MenuPicker picker = _pickers[i];
            picker.DrawText(spriteBatch, font);
            RectangleF bounds = picker.Bounds;
            UiText.DrawTruncatedOutlinedString(
                spriteBatch,
                captionFont,
                _about[i],
                new Vector2(bounds.X + 6f, bounds.Bottom + 8f),
                bounds.Width - 12f,
                picker.IsFocused ? UiPalette.TextPrimary : UiPalette.TextMuted,
                UiPalette.TextOutline);
        }

        if (_note.Length > 0)
        {
            UiText.DrawCenteredText(spriteBatch, captionFont, _note, in _noteBox, UiPalette.TextMuted, UiPalette.TextOutline, 1f);
        }
    }
}
