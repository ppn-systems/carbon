// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Creatures.Definitions;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World.Activities;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Controls.Layout;
using Carbon.Desktop.Ui.Controls.Text;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;

namespace Carbon.Desktop.Hud.Codex.Bestiary;

/// <summary>The bestiary (ADR-079): a wall of the filtered creatures and the page of the chosen one.</summary>
internal sealed class CodexBestiaryPage : ICodexPage
{
    private static readonly string[] s_filterKeys = ["codex.filter.all", "codex.filter.overworld", "codex.filter.cavern", "codex.filter.bosses"];

    private readonly CodexBestiary _bestiary = new();
    private readonly CreaturePage _page;
    private readonly CreatureDrops _drops;
    private readonly UiScrollBar _bar = new();
    private readonly IWorldCombatView _combat;
    private readonly ICodexSession _codex;

    public CodexBestiaryPage(IWorldCombatView combat, IWorldInventoryView inventory, ICodexSession codex)
    {
        _combat = combat;
        _codex = codex;
        _page = new CreaturePage(combat, codex);
        _drops = new CreatureDrops(combat, inventory, codex);
    }

    public void Prepare(in CodexFrame frame)
    {
        CodexBestiaryLayout layout = this.Rebuild(frame.Layout, frame.State);
        _ = this.FitDrops(layout, frame.State);
    }

    public void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, in CodexFrame frame)
    {
        CodexBestiaryLayout layout = new(frame.Layout);
        CodexModalState state = frame.State;
        for (int f = 0; f < CodexBestiaryLayout.Filters; f++)
        {
            RectangleF chip = layout.FilterRect(f);
            UiChip.Draw(spriteBatch, skin, in chip, (int)state.BestiaryFilter == f, Over(chip, frame.Mouse));
        }

        MonsterDefinition? chosen = _bestiary.Chosen(state.SelectedMonsterArchetypeId);
        CodexCellGrid wall = layout.Wall(state.BestiaryScroll);
        for (int c = 0; wall.TryGet(c, _bestiary.Species.Count, out int index, out RectangleF cell); c++)
        {
            MonsterDefinition monster = _bestiary.Species[index];
            CreatureCell.DrawSkin(spriteBatch, skin, in cell, monster, Over(cell, frame.Mouse), monster == chosen);
        }

        _bar.Draw(spriteBatch, skin, layout.Track, state.BestiaryScroll, frame.Mouse);
        if (chosen is not null)
        {
            CreatureStudy study = CreatureStudy.Of(_combat, _codex, chosen);
            _page.DrawSkin(spriteBatch, skin, in frame, layout, in study);
            _drops.DrawSkin(spriteBatch, skin, in frame, layout.Drops(study.Places, state.DropScroll), in study);
        }
    }

    public void DrawGeometry(GeometryBatch batch, in CodexFrame frame)
    {
        CodexBestiaryLayout layout = new(frame.Layout);
        CodexCellGrid wall = layout.Wall(frame.State.BestiaryScroll);
        for (int c = 0; frame.Art is { } art && wall.TryGet(c, _bestiary.Species.Count, out int index, out RectangleF cell); c++)
        {
            CreatureStudy shown = CreatureStudy.Of(_combat, _codex, _bestiary.Species[index]);
            CreatureCell.DrawFigure(batch, art, in shown, in cell);
        }

        if (_bestiary.Chosen(frame.State.SelectedMonsterArchetypeId) is { } chosen)
        {
            CreatureStudy study = CreatureStudy.Of(_combat, _codex, chosen);
            CreaturePage.DrawGeometry(batch, in frame, layout, in study);
            _drops.DrawGeometry(batch, in frame, layout.Drops(study.Places, frame.State.DropScroll), in study);
        }
    }

    public void DrawText(SpriteBatch spriteBatch, NineSliceUiSkin skin, in CodexFrame frame)
    {
        CodexBestiaryLayout layout = new(frame.Layout);
        CodexModalState state = frame.State;
        for (int f = 0; f < CodexBestiaryLayout.Filters; f++)
        {
            RectangleF chip = layout.FilterRect(f);
            UiChip.DrawText(spriteBatch, frame.Font, GameText.Get(s_filterKeys[f]), in chip, (int)state.BestiaryFilter == f);
        }

        string? tip = null;
        RectangleF anchor = default;
        CodexCellGrid wall = layout.Wall(state.BestiaryScroll);
        for (int c = 0; wall.TryGet(c, _bestiary.Species.Count, out int index, out RectangleF cell); c++)
        {
            CreatureStudy shown = CreatureStudy.Of(_combat, _codex, _bestiary.Species[index]);
            CreatureCell.DrawText(spriteBatch, frame.Font, in shown, in cell);
            if (Over(cell, frame.Mouse))
            {
                tip = CreatureCell.Name(in shown);
                anchor = cell;
            }
        }

        if (_bestiary.Chosen(state.SelectedMonsterArchetypeId) is { } chosen)
        {
            CreatureStudy study = CreatureStudy.Of(_combat, _codex, chosen);
            _page.DrawText(spriteBatch, in frame, layout, in study);
            _drops.DrawText(
                spriteBatch, skin, in frame, layout.Drops(study.Places, state.DropScroll), layout.DropsCaptionY(study.Places), in study);
        }

        if (tip is not null)
        {
            TextTip.Draw(spriteBatch, skin, frame.Font, tip, in anchor, frame.ViewportWidth, frame.ViewportHeight);
        }
    }

    public void DrawOverlay(SpriteBatch spriteBatch, GeometryBatch geometryBatch, NineSliceUiSkin skin, in CodexFrame frame)
    {
        if (_bestiary.Chosen(frame.State.SelectedMonsterArchetypeId) is { } chosen)
        {
            CreatureStudy study = CreatureStudy.Of(_combat, _codex, chosen);
            CodexCellGrid grid = new CodexBestiaryLayout(frame.Layout).Drops(study.Places, frame.State.DropScroll);
            _drops.DrawCard(in frame, grid, in study);
        }
    }

    public void HandleClick(Vector2 point, in CodexModalLayout modal, CodexModalState state)
    {
        CodexBestiaryLayout layout = new(modal);
        for (int f = 0; f < CodexBestiaryLayout.Filters; f++)
        {
            if (layout.FilterRect(f).Contains(point))
            {
                state.BestiaryFilter = (CodexBestiaryFilter)f;
                _ = state.BestiaryScroll.MoveTo(0);
                _ = this.Rebuild(modal, state);
                state.SelectedMonsterArchetypeId = _bestiary.Species.Count > 0 ? _bestiary.Species[0].ArchetypeId : (ushort)0;
                return;
            }
        }

        _ = this.Rebuild(modal, state);
        CodexCellGrid drops = this.FitDrops(layout, state);
        if (_bar.HandlePointer(layout.Track, state.BestiaryScroll, point, pressed: true, down: true)
            || _drops.HandlePointer(drops, state, point, pressed: true, down: true))
        {
            return;
        }

        if (layout.Wall(state.BestiaryScroll).TryHit(point, _bestiary.Species.Count, out int index))
        {
            state.SelectedMonsterArchetypeId = _bestiary.Species[index].ArchetypeId;
            return;
        }

        if (_bestiary.Chosen(state.SelectedMonsterArchetypeId) is { } chosen)
        {
            CreatureStudy study = CreatureStudy.Of(_combat, _codex, chosen);
            if (!CreaturePage.HandleClick(point, layout, in study, state))
            {
                _ = _drops.HandleClick(point, drops, state, in study);
            }
        }
    }

    public void Scroll(int rows, Vector2 point, in CodexModalLayout modal, CodexModalState state)
    {
        CodexBestiaryLayout layout = this.Rebuild(modal, state);
        _ = this.FitDrops(layout, state);

        // The wheel moves what it is over: the drops when they overflow, else the wall.
        ScrollRange range = modal.RightPane.Contains(point) && state.DropScroll.IsScrollable ? state.DropScroll : state.BestiaryScroll;
        _ = range.Step(rows);
    }

    public void Drag(Vector2 point, bool down, in CodexModalLayout modal, CodexModalState state)
    {
        CodexBestiaryLayout layout = new(modal);
        _ = _bar.HandlePointer(layout.Track, state.BestiaryScroll, point, pressed: false, down);
        int places = _bestiary.Chosen(state.SelectedMonsterArchetypeId)?.PreferredBiomes.Count ?? 0;
        _ = _drops.HandlePointer(layout.Drops(places, state.DropScroll), state, point, pressed: false, down);
    }

    public void CollectFocus(HudFocusTargets targets, in CodexModalLayout modal, CodexModalState state)
    {
        CodexBestiaryLayout layout = this.Rebuild(modal, state);
        CodexCellGrid drops = this.FitDrops(layout, state);
        for (int f = 0; f < CodexBestiaryLayout.Filters; f++)
        {
            targets.Add(layout.FilterRect(f));
        }

        CodexCellGrid wall = layout.Wall(state.BestiaryScroll);
        for (int c = 0; wall.TryGet(c, _bestiary.Species.Count, out _, out RectangleF cell); c++)
        {
            targets.Add(cell);
        }

        if (_bestiary.Chosen(state.SelectedMonsterArchetypeId) is { } chosen)
        {
            CreatureStudy study = CreatureStudy.Of(_combat, _codex, chosen);
            CreaturePage.CollectFocus(targets, layout, in study);
            _drops.CollectFocus(targets, drops, in study);
        }
    }

    private static bool Over(in RectangleF rect, Vector2? mouse) => mouse is { } point && rect.Contains(point);

    private CodexBestiaryLayout Rebuild(in CodexModalLayout modal, CodexModalState state)
    {
        CodexBestiaryLayout layout = new(modal);
        _bestiary.Filter(_combat, state.BestiaryFilter);
        layout.Wall(state.BestiaryScroll).Fit(_bestiary.Species.Count);
        return layout;
    }

    private CodexCellGrid FitDrops(CodexBestiaryLayout layout, CodexModalState state)
    {
        if (_bestiary.Chosen(state.SelectedMonsterArchetypeId) is not { } chosen)
        {
            state.DropScroll.Resize(0, 0);
            return layout.Drops(0, state.DropScroll);
        }

        CreatureStudy study = CreatureStudy.Of(_combat, _codex, chosen);
        return _drops.Fit(layout, state, in study);
    }
}
