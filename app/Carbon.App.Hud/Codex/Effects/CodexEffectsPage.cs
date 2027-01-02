// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.App.Abstractions.Localization;
using Carbon.App.Abstractions.Localization.Text;
using Carbon.App.Abstractions.World.Activities;
using Carbon.App.Abstractions.World.Ports;
using Carbon.App.Hud.Common;
using Carbon.App.Ui.Controls;
using Carbon.App.Ui.Controls.Layout;
using Carbon.App.Ui.Controls.Text;
using Carbon.App.Ui.Skin;
using Carbon.Combat.Statuses;
using Carbon.Combat.Statuses.Config;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.Windowing.Input;

namespace Carbon.App.Hud.Codex.Effects;

/// <summary>The status effects (prompt 452): a wall of every effect there is and the page of the chosen one.</summary>
internal sealed class CodexEffectsPage(IWorldCombatView combat, IWorldInventoryView inventory, ICodexSession codex, ICodexEffectIcons? icons)
    : ICodexPage, IFocusSlider
{
    private static readonly string[] s_filterKeys = ["codex.filter.all", "codex_effect.good", "codex_effect.bad"];

    private readonly CodexEffectWriter _writer = new(combat, inventory, codex);
    private readonly CodexProse _prose = new();
    private readonly DerivedTextCache _names = new("status_effects.", ".name");
    private readonly List<StatusEffectDefinition> _shown = new(64);
    private readonly UiScrollBar _wallBar = new();
    private readonly UiScrollBar _textBar = new();

    // What the prose was broken for: the words, the room and everything a name can depend on.
    private (ushort Effect, int Version, float Width, BitmapFont? Font, object? Effects, object? Monsters, object? Items, object? Seen, bool All) _broken;
    private ScrollRange? _textScroll;

    /// <summary>Gets the lines of the chosen effect's page.</summary>
    internal CodexProse Prose => _prose;

    /// <summary>Gets the effects the wall shows, in the catalog's order.</summary>
    internal IReadOnlyList<StatusEffectDefinition> Shown => _shown;

    public void Prepare(in CodexFrame frame)
    {
        CodexEffectsLayout layout = this.Rebuild(frame.Layout, frame.State);
        this.Break(frame.Font, in layout, frame.State);
    }

    public void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, in CodexFrame frame)
    {
        CodexEffectsLayout layout = new(frame.Layout);
        CodexModalState state = frame.State;
        for (int f = 0; f < CodexEffectsLayout.Filters; f++)
        {
            RectangleF chip = layout.FilterRect(f);
            UiChip.Draw(spriteBatch, skin, in chip, (int)state.EffectsFilter == f, Over(chip, frame.Mouse));
        }

        StatusEffectDefinition? chosen = this.Chosen(state);
        CodexCellGrid wall = layout.Wall(state.EffectScroll);
        for (int c = 0; wall.TryGet(c, _shown.Count, out int index, out RectangleF cell); c++)
        {
            UiRow.Draw(spriteBatch, skin, in cell, Over(cell, frame.Mouse), _shown[index] == chosen);
        }

        RectangleF text = layout.Text;
        for (int i = state.EffectTextScroll.First; i < _prose.Count; i++)
        {
            if (_prose[i].IsLink && _prose.TryGetRect(i, in text, state.EffectTextScroll.First, out RectangleF row))
            {
                UiRow.Draw(spriteBatch, skin, in row, Over(row, frame.Mouse));
            }
        }

        _wallBar.Draw(spriteBatch, skin, layout.Track, state.EffectScroll, frame.Mouse);
        _textBar.Draw(spriteBatch, skin, layout.TextTrack, state.EffectTextScroll, frame.Mouse);
    }

    public void DrawGeometry(GeometryBatch batch, in CodexFrame frame)
    {
        CodexEffectsLayout layout = new(frame.Layout);
        CodexCellGrid wall = layout.Wall(frame.State.EffectScroll);
        for (int c = 0; wall.TryGet(c, _shown.Count, out int index, out RectangleF cell); c++)
        {
            RectangleF icon = CodexEffectsLayout.IconIn(in cell);
            this.DrawIcon(batch, in frame, _shown[index], in icon);
        }

        if (this.Chosen(frame.State) is { } chosen)
        {
            RectangleF icon = layout.PageIcon;
            this.DrawIcon(batch, in frame, chosen, in icon);
        }
    }

    public void DrawText(SpriteBatch spriteBatch, NineSliceUiSkin skin, in CodexFrame frame)
    {
        CodexEffectsLayout layout = new(frame.Layout);
        CodexModalState state = frame.State;
        BitmapFont font = frame.Font;
        for (int f = 0; f < CodexEffectsLayout.Filters; f++)
        {
            RectangleF chip = layout.FilterRect(f);
            UiChip.DrawText(spriteBatch, font, GameText.Get(s_filterKeys[f]), in chip, (int)state.EffectsFilter == f);
        }

        CodexCellGrid wall = layout.Wall(state.EffectScroll);
        for (int c = 0; wall.TryGet(c, _shown.Count, out int index, out RectangleF cell); c++)
        {
            RectangleF name = CodexEffectsLayout.NameIn(in cell);
            _ = TwoLineText.Draw(spriteBatch, font, this.Name(_shown[index]), in name, UiPalette.TextPrimary, centered: true);
        }

        if (this.Chosen(state) is not { } chosen)
        {
            return;
        }

        RectangleF title = layout.Title;
        RectangleF heading = new(title.X, title.Y, title.Width, 48f);
        _ = TwoLineText.Draw(spriteBatch, font, this.Name(chosen), in heading, UiPalette.TextWarm, centered: false, UiMetrics.TitleScale);
        bool good = chosen.Category == StatusCategory.Buff;
        CodexText.At(
            spriteBatch, font, GameText.Get(s_filterKeys[good ? 1 : 2]), title.X, title.Y + 52f, title.Width,
            good ? CardColors.Good : CardColors.Bad);

        RectangleF text = layout.Text;
        _prose.Draw(spriteBatch, font, in text, state.EffectTextScroll.First);
    }

    public void HandleClick(Vector2 point, in CodexModalLayout modal, CodexModalState state)
    {
        CodexEffectsLayout layout = this.Rebuild(modal, state);
        for (int f = 0; f < CodexEffectsLayout.Filters; f++)
        {
            if (layout.FilterRect(f).Contains(point))
            {
                state.EffectsFilter = (CodexEffectsFilter)f;
                _ = state.EffectScroll.MoveTo(0);
                _ = this.Rebuild(modal, state);
                state.SelectedEffectId = _shown.Count > 0 ? _shown[0].Id : (ushort)0;
                return;
            }
        }

        if (_wallBar.HandlePointer(layout.Track, state.EffectScroll, point, pressed: true, down: true)
            || _textBar.HandlePointer(layout.TextTrack, state.EffectTextScroll, point, pressed: true, down: true))
        {
            return;
        }

        if (layout.Wall(state.EffectScroll).TryHit(point, _shown.Count, out int index))
        {
            state.SelectedEffectId = _shown[index].Id;
            _ = state.EffectTextScroll.MoveTo(0);
            return;
        }

        RectangleF text = layout.Text;
        for (int i = state.EffectTextScroll.First; i < _prose.Count; i++)
        {
            CodexProseLine line = _prose[i];
            if (line.IsLink && _prose.TryGetRect(i, in text, state.EffectTextScroll.First, out RectangleF row) && row.Contains(point))
            {
                if (line.Item != 0)
                {
                    state.ShowItem(line.Item);
                }
                else
                {
                    state.ShowMonster(line.Monster);
                }

                return;
            }
        }
    }

    public void Scroll(int rows, Vector2 point, in CodexModalLayout modal, CodexModalState state)
    {
        _ = this.Rebuild(modal, state);

        // The wheel moves what it is over: the text when it overflows, else the wall.
        ScrollRange range = modal.RightPane.Contains(point) && state.EffectTextScroll.IsScrollable ? state.EffectTextScroll : state.EffectScroll;
        _ = range.Step(rows);
    }

    public void Drag(Vector2 point, bool down, in CodexModalLayout modal, CodexModalState state)
    {
        CodexEffectsLayout layout = new(modal);
        _ = _wallBar.HandlePointer(layout.Track, state.EffectScroll, point, pressed: false, down);
        _ = _textBar.HandlePointer(layout.TextTrack, state.EffectTextScroll, point, pressed: false, down);
    }

    public void CollectFocus(FocusTargets targets, in CodexModalLayout modal, CodexModalState state)
    {
        CodexEffectsLayout layout = this.Rebuild(modal, state);
        for (int f = 0; f < CodexEffectsLayout.Filters; f++)
        {
            targets.Add(layout.FilterRect(f));
        }

        CodexCellGrid wall = layout.Wall(state.EffectScroll);
        for (int c = 0; wall.TryGet(c, _shown.Count, out _, out RectangleF cell); c++)
        {
            targets.Add(cell);
        }

        RectangleF text = layout.Text;
        for (int i = state.EffectTextScroll.First; i < _prose.Count; i++)
        {
            if (_prose[i].IsLink && _prose.TryGetRect(i, in text, state.EffectTextScroll.First, out RectangleF row))
            {
                targets.Add(row);
            }
        }

        // A text with more lines than room takes the keyboard too: Left and Right move it a line.
        if (state.EffectTextScroll.IsScrollable)
        {
            _textScroll = state.EffectTextScroll;
            targets.AddSlider(layout.TextTrack, this, 0);
        }
    }

    public bool TryFollowFocus(in RectangleF focused, bool backwards, in CodexModalLayout modal, CodexModalState state, out RectangleF next) =>
        this.Rebuild(modal, state).Wall(state.EffectScroll).TryFollow(in focused, backwards, _shown.Count, out next);

    bool IFocusSlider.TakeKey(int index, EditingKey key)
    {
        if (_textScroll is not { } scroll)
        {
            return false;
        }

        return key switch
        {
            EditingKey.Left => scroll.Step(-1),
            EditingKey.Right => scroll.Step(1),
            EditingKey.Home => scroll.MoveTo(0),
            EditingKey.End => scroll.MoveTo(scroll.Max),
            EditingKey.Backspace or EditingKey.Delete or _ => false,
        };
    }

    private static bool Over(in RectangleF rect, Vector2? mouse) => mouse is { } point && rect.Contains(point);

    private string Name(StatusEffectDefinition def) => _names.Text(def.Key, def.Key);

    private StatusEffectDefinition? Chosen(CodexModalState state)
    {
        for (int i = 0; i < _shown.Count; i++)
        {
            if (_shown[i].Id == state.SelectedEffectId)
            {
                return _shown[i];
            }
        }

        return _shown.Count > 0 ? _shown[0] : null;
    }

    private void DrawIcon(GeometryBatch batch, in CodexFrame frame, StatusEffectDefinition def, in RectangleF rect) =>
        icons?.Draw(batch, combat.StatusEffectDefinitions, frame.Art, def.Id, in rect);

    private CodexEffectsLayout Rebuild(in CodexModalLayout modal, CodexModalState state)
    {
        CodexEffectsLayout layout = new(modal);
        _shown.Clear();
        IReadOnlyList<StatusEffectDefinition> all = combat.StatusEffectDefinitions.Effects;
        for (int i = 0; i < all.Count; i++)
        {
            bool wanted = state.EffectsFilter switch
            {
                CodexEffectsFilter.Good => all[i].Category == StatusCategory.Buff,
                CodexEffectsFilter.Bad => all[i].Category == StatusCategory.Debuff,
                CodexEffectsFilter.All or _ => true,
            };
            if (wanted)
            {
                _shown.Add(all[i]);
            }
        }

        layout.Wall(state.EffectScroll).Fit(_shown.Count);
        return layout;
    }

    // Writes the chosen effect's page, once for what it was written from.
    private void Break(BitmapFont font, in CodexEffectsLayout layout, CodexModalState state)
    {
        RectangleF room = layout.Text;
        if (this.Chosen(state) is not { } chosen)
        {
            _prose.Clear();
            _broken = default;
            state.EffectTextScroll.Resize(0, 0);
            return;
        }

        (ushort, int, float, BitmapFont?, object?, object?, object?, object?, bool) wanted = (
            chosen.Id, GameText.Current.Version, room.Width, font, combat.StatusEffectDefinitions, combat.Monsters.Current,
            inventory.Items.Rules, codex.View, combat.IsLocalPlayerCreative);
        if (_broken != wanted)
        {
            if (_broken.Effect != chosen.Id)
            {
                _ = state.EffectTextScroll.MoveTo(0);
            }

            _broken = wanted;
            _writer.Write(_prose, font, room.Width, chosen);
        }

        state.EffectTextScroll.Resize(_prose.Count, Math.Max(1, (int)(room.Height / CodexProse.LineHeight)));
    }
}
