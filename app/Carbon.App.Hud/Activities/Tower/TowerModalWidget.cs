// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.App.Abstractions.Localization;
using Carbon.App.Abstractions.Localization.Text;
using Carbon.App.Abstractions.World.Activities.Runs;
using Carbon.App.Abstractions.World.Ports;
using Carbon.App.Abstractions.World.Views;
using Carbon.App.Hud.Common;
using Carbon.App.Hud.Common.Frames;
using Carbon.App.Hud.ItemCells;
using Carbon.App.Hud.ItemCells.Cards;
using Carbon.App.Ui.Controls.Layout;
using Carbon.App.Ui.Controls.Text;
using Carbon.App.Ui.Skin;
using Carbon.App.Ui.Skin.Elements;
using Carbon.App.Ui.Skin.Panels;
using Carbon.Contracts.Adventures.Towers;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Items.Containers;
using Carbon.Items.Tower;

namespace Carbon.App.Hud.Activities.Tower;

/// <summary>
/// The Tower Keeper's window (ADR-225 D9): the tower drawn floor over floor, and of the chosen floor the monsters' level
/// beside the hero's own stage, the time, what passing it brings and what waits at the keeper. Everything shown comes from
/// the server's last reply.
/// </summary>
internal sealed class TowerModalWidget
{
    private const int MostCells = 40;
    private const int WaitingCells = 5;
    private const int FloorsAbove = 8;
    private const int HighestRow = 5;

    private readonly ITowerSession _tower;
    private readonly IWorldInventoryView _inventory;
    private readonly IWorldCombatView _combat;
    private readonly ItemCardPopup _card;
    private readonly ScrollRange _scroll = new();
    private readonly (RectangleF Rect, uint Id, int Count)[] _cells = new (RectangleF, uint, int)[MostCells];
    private readonly CachedLabel<(int Floor, int Version)>[] _numbers = CachedLabel<(int Floor, int Version)>.Rows(TowerWindowLayout.VisibleFloors);
    private readonly CachedLabel<(int Floor, int Version)> _title = new();
    private readonly CachedLabel<(int Floor, int Stage, int Version)> _level = new();
    private readonly CachedLabel<(int Seconds, int Version)> _time = new();
    private readonly CachedLabel<(int Value, int Version)> _sureLine = new();
    private readonly CachedLabel<(int Value, int Version)> _drawnLine = new();
    private readonly CachedLabel<(int Value, int Version)> _best = new();
    private readonly CachedLabel<(int Value, int Version)> _climb = new();
    private readonly CachedLabel<(int Value, int Version)> _reason = new();
    private readonly CachedLabel<(int Value, int Version)> _more = new();
    private int _cellCount;
    private bool _placed;

    internal TowerModalWidget(ITowerSession tower, IWorldInventoryView inventory, IWorldCombatView combat, ItemCardFactory cards)
    {
        _tower = tower;
        _inventory = inventory;
        _combat = combat;
        _card = cards.Card();
    }

    /// <summary>Gets the chosen floor.</summary>
    public int Chosen { get; private set; } = 1;

    /// <summary>Gets the floor of the top line of the drawn tower.</summary>
    public int TopFloor => _scroll.Total - _scroll.First;

    /// <summary>Forgets the choice: the next view opens on the highest floor a climb may start at.</summary>
    public void Reset()
    {
        _placed = false;
        this.Chosen = 1;
        _card.Hide();
    }

    /// <summary>Lays the tower out for <paramref name="view"/>, and on the first one chooses the floor to climb on from.</summary>
    public void Follow(in TowerView view)
    {
        if (!view.HasProgress)
        {
            return;
        }

        int total = Math.Min(TowerRules.HighestNamedFloor, Math.Max(TowerWindowLayout.VisibleFloors, view.HighestFloor + FloorsAbove));
        total = Math.Max(total, this.Chosen);
        int top = this.TopFloor;
        _scroll.Resize(total, TowerWindowLayout.VisibleFloors);
        if (!_placed)
        {
            _placed = true;
            this.Chosen = TowerRules.HighestStart(view.HighestFloor);
            _ = _scroll.MoveTo(total - Math.Max(1, (int)view.HighestFloor) - HighestRow);
        }
        else if (top > 0)
        {
            _ = _scroll.MoveTo(total - top);
        }
    }

    /// <summary>Turns the wheel over the tower: towards the player shows lower floors.</summary>
    public void Wheel(int notches) => _ = _scroll.Step(notches);

    /// <summary>Chooses <paramref name="floor"/> and brings it into sight, with more of the tower above as it is reached.</summary>
    public void Choose(int floor)
    {
        this.Chosen = Math.Clamp(floor, 1, TowerRules.HighestNamedFloor);
        if (this.Chosen > _scroll.Total)
        {
            _scroll.Resize(this.Chosen, TowerWindowLayout.VisibleFloors);
            _ = _scroll.MoveTo(0);
        }

        _ = _scroll.Reveal(_scroll.Total - this.Chosen);
    }

    /// <summary>What a click asks for, if anything; a floor asked for is returned in <paramref name="floor"/>.</summary>
    public TowerClick HitTest(in TowerView view, in RectangleF panel, Vector2 mouse, out int floor)
    {
        floor = this.Chosen;
        if (!view.HasProgress)
        {
            return TowerClick.None;
        }

        if (TowerWindowLayout.Climb(in panel).Contains(mouse))
        {
            return TowerRules.CanStartAt(this.Chosen, view.HighestFloor) ? TowerClick.Enter : TowerClick.None;
        }

        if (view.HasWaiting && TowerWindowLayout.Claim(in panel).Contains(mouse))
        {
            return TowerClick.Claim;
        }

        if (TowerWindowLayout.Up(in panel).Contains(mouse))
        {
            return TowerClick.Up;
        }

        if (TowerWindowLayout.Down(in panel).Contains(mouse))
        {
            return TowerClick.Down;
        }

        for (int row = 0; row < TowerWindowLayout.VisibleFloors; row++)
        {
            if (TowerWindowLayout.FloorRow(in panel, row).Contains(mouse) && this.TopFloor - row >= 1)
            {
                floor = this.TopFloor - row;
                return TowerClick.Floor;
            }
        }

        return TowerClick.None;
    }

    /// <summary>Draws the window on the shared frame (docs/art/hud-ui.md).</summary>
    public void Render(in WindowFrame f, bool pointerDown)
    {
        TowerView view = _tower.View;
        this.Follow(in view);
        RectangleF panel = TowerWindowLayout.Panel(f.ViewportWidth, f.ViewportHeight);
        TowerChestPage page = view.HasProgress ? TowerChestPage.Of(in view, this.Chosen) : default;
        this.Fill(in view, in panel, in page);

        f.SpriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: f.ScreenProj);
        this.DrawSkin(in f, in view, in panel, pointerDown);
        f.SpriteBatch.End();

        f.Geometry.Begin(f.ScreenProj);
        UiWindowFrame.DrawCloseGlyph(f.Geometry, in panel);
        this.DrawGeometry(in f, in view, in panel);
        f.Geometry.End();

        f.SpriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: f.ScreenProj);
        this.DrawText(in f, in view, in panel, in page, pointerDown);
        f.SpriteBatch.End();
        this.DrawCard(in f);
    }

    private bool IsTaken(in TowerView view) => this.Chosen <= view.HighestFloor;

    // The cells of the frame: the chest of the chosen floor, then what waits.
    private void Fill(in TowerView view, in RectangleF panel, in TowerChestPage page)
    {
        _cellCount = 0;
        if (!view.HasProgress)
        {
            return;
        }

        if (!this.IsTaken(in view))
        {
            RectangleF chest = TowerWindowLayout.Chest(in panel);
            float drawnTop = TowerWindowLayout.CellsTop;
            if (!page.Sure.IsEmpty)
            {
                this.Add(page.Sure.Span, in chest, TowerWindowLayout.CellsTop, MostCells);
                drawnTop = TowerWindowLayout.DrawnBelowSureTop;
            }

            this.Add(page.Drawn.Span, in chest, drawnTop, MostCells);
        }

        if (view.HasWaiting)
        {
            RectangleF waiting = TowerWindowLayout.Waiting(in panel);
            this.Add(view.Waiting.Span, in waiting, TowerWindowLayout.WaitingTop, WaitingCells);
        }
    }

    private void Add(ReadOnlySpan<TowerItemWire> items, in RectangleF card, float top, int most)
    {
        for (int i = 0; i < items.Length && i < most && _cellCount < MostCells; i++)
        {
            _cells[_cellCount++] = (TowerWindowLayout.Cell(in card, top, i), items[i].ItemId, items[i].Count);
        }
    }

    private void DrawSkin(in WindowFrame f, in TowerView view, in RectangleF panel, bool pointerDown)
    {
        SpriteBatch spriteBatch = f.SpriteBatch;
        NineSliceUiSkin skin = f.Skin;
        RectangleF close = TowerWindowLayout.Close(in panel);
        UiWindowFrame.Draw(spriteBatch, skin, in panel, UiButton.Resolve(in close, f.Mouse, pointerDown));
        if (!view.HasProgress)
        {
            return;
        }

        RectangleF chest = TowerWindowLayout.Chest(in panel);
        UiSurface.DrawCard(spriteBatch, skin, in chest);
        RectangleF up = TowerWindowLayout.Up(in panel);
        UiButton.Draw(spriteBatch, skin, in up, UiButtonKind.Secondary, UiButton.Resolve(in up, f.Mouse, pointerDown));
        RectangleF down = TowerWindowLayout.Down(in panel);
        UiButton.Draw(spriteBatch, skin, in down, UiButtonKind.Secondary, UiButton.Resolve(in down, f.Mouse, pointerDown, this.Chosen > 1));
        if (view.HasWaiting)
        {
            RectangleF waiting = TowerWindowLayout.Waiting(in panel);
            UiSurface.DrawCard(spriteBatch, skin, in waiting);
            RectangleF claim = TowerWindowLayout.Claim(in panel);
            UiButton.Draw(spriteBatch, skin, in claim, UiButtonKind.Secondary, UiButton.Resolve(in claim, f.Mouse, pointerDown));
        }

        RectangleF climb = TowerWindowLayout.Climb(in panel);
        bool open = TowerRules.CanStartAt(this.Chosen, view.HighestFloor);
        UiButton.Draw(spriteBatch, skin, in climb, UiButtonKind.Primary, UiButton.Resolve(in climb, f.Mouse, pointerDown, open));
        for (int i = 0; i < _cellCount; i++)
        {
            RectangleF cell = _cells[i].Rect;
            ItemCell.Draw(spriteBatch, skin, in cell, this.State(i) with { Hover = f.Mouse is { } point && cell.Contains(point) });
        }
    }

    private void DrawGeometry(in WindowFrame f, in TowerView view, in RectangleF panel)
    {
        if (!view.HasProgress)
        {
            return;
        }

        float time = f.ReduceMotion ? 0f : f.AnimTime;
        for (int row = 0; row < TowerWindowLayout.VisibleFloors; row++)
        {
            int floor = this.TopFloor - row;
            if (floor < 1)
            {
                break;
            }

            RectangleF line = TowerWindowLayout.FloorRow(in panel, row);
            bool hover = f.Mouse is { } point && line.Contains(point);
            TowerPillar.DrawFloor(f.Geometry, in line, floor, view.HighestFloor, floor == this.Chosen, hover, time);
        }

        RectangleF up = TowerWindowLayout.Up(in panel);
        TowerPillar.DrawArrow(f.Geometry, up.Center, up: true, UiPalette.TextPrimary);
        RectangleF down = TowerWindowLayout.Down(in panel);
        TowerPillar.DrawArrow(f.Geometry, down.Center, up: false, this.Chosen > 1 ? UiPalette.TextPrimary : UiPalette.TextDisabled);
        for (int i = 0; i < _cellCount; i++)
        {
            RectangleF cell = _cells[i].Rect;
            ItemCell.DrawIcon(f.Geometry, f.Art, in cell, this.State(i), f.AnimTime, f.Quality);
        }
    }

    private void DrawText(in WindowFrame f, in TowerView view, in RectangleF panel, in TowerChestPage page, bool pointerDown)
    {
        SpriteBatch spriteBatch = f.SpriteBatch;
        BitmapFont font = f.Font;
        UiWindowFrame.DrawTitle(spriteBatch, font, GameText.Get("tower.title"), panel.X + UiMetrics.WindowInset, panel.Y, panel.Width - 72f);
        if (!view.HasProgress)
        {
            string waiting = GameText.Get(view.Error == TowerError.None ? "tower.loading" : TowerText.ErrorKey(view.Error));
            UiText.DrawCenteredText(spriteBatch, font, waiting, in panel, UiPalette.TextMuted, UiPalette.TextOutline, UiMetrics.BodyScale);
            return;
        }

        this.DrawTowerText(in f, in view, in panel);
        this.DrawFloorText(in f, in panel);
        this.DrawChestText(in f, in view, in panel, in page);
        this.DrawWaitingText(in f, in view, in panel, pointerDown);
        this.DrawClimbText(in f, in view, in panel, pointerDown);
        for (int i = 0; i < _cellCount; i++)
        {
            RectangleF cell = _cells[i].Rect;
            ItemCell.DrawText(spriteBatch, f.Skin, f.Fonts, in cell, this.State(i));
        }
    }

    private void DrawTowerText(in WindowFrame f, in TowerView view, in RectangleF panel)
    {
        int version = GameText.Current.Version;
        for (int row = 0; row < TowerWindowLayout.VisibleFloors; row++)
        {
            int floor = this.TopFloor - row;
            if (floor < 1)
            {
                break;
            }

            RectangleF line = TowerWindowLayout.FloorRow(in panel, row);
            RectangleF number = new(line.X + 2f, line.Y, 52f, line.Height);
            string text = _numbers[row].Get((floor, version), static k => NumberText.Ungrouped(k.Floor));
            UiText.DrawCenteredText(
                f.SpriteBatch, f.Font, text, in number, floor == this.Chosen ? UiPalette.TextWarm : UiPalette.TextPrimary, UiPalette.TextOutline, UiMetrics.CaptionScale);
        }

        RectangleF best = TowerWindowLayout.Best(in panel);
        string highest = view.HighestFloor == 0
            ? GameText.Get("tower.window.none")
            : _best.Get((view.HighestFloor, version), static k => GameText.Format("tower.window.best", TextArg.Ungrouped("floor", k.Value)));
        UiText.DrawCenteredTruncatedText(f.SpriteBatch, f.Font, highest, in best, best.Width, UiPalette.TextMuted, UiPalette.TextOutline, UiMetrics.CaptionScale);
    }

    private void DrawFloorText(in WindowFrame f, in RectangleF panel)
    {
        SpriteBatch spriteBatch = f.SpriteBatch;
        BitmapFont font = f.Font;
        int version = GameText.Current.Version;
        ColorRgba outline = UiPalette.TextOutline;
        RectangleF title = TowerWindowLayout.Title(in panel);
        string name = _title.Get((this.Chosen, version), static k => GameText.Format("tower.window.floor", TextArg.Ungrouped("floor", k.Floor)));
        UiText.DrawTruncatedOutlinedString(spriteBatch, font, name, new Vector2(title.X, title.Y), title.Width * 0.6f, UiPalette.TextWarm, outline, UiMetrics.TitleScale);
        if (TowerRules.IsBossFloor(this.Chosen))
        {
            RectangleF boss = new(title.X + (title.Width * 0.6f), title.Y, title.Width * 0.4f, title.Height);
            UiText.DrawCenteredTruncatedText(spriteBatch, font, GameText.Get("tower.window.boss"), in boss, boss.Width, UiPalette.DangerText, outline, UiMetrics.BodyScale);
        }

        int level = TowerRules.LevelOf(this.Chosen);
        int stage = _combat.Progression?.Current?.StagePower.GetEquivalentStage(_combat.LocalPlayerPower) ?? 1;
        RectangleF line = TowerWindowLayout.Level(in panel);
        string levels = _level.Get(
            (this.Chosen, stage, version),
            static k => GameText.Format("tower.window.level", TextArg.Ungrouped("level", TowerRules.LevelOf(k.Floor)), TextArg.Ungrouped("stage", k.Stage)));
        UiText.DrawTruncatedOutlinedString(spriteBatch, font, levels, new Vector2(line.X, line.Y), line.Width, UiPalette.TextPrimary, outline, UiMetrics.BodyScale);
        RectangleF word = TowerWindowLayout.Difficulty(in panel);
        UiText.DrawTruncatedOutlinedString(
            spriteBatch, font, GameText.Get(TowerText.DifficultyKey(level, stage)), new Vector2(word.X, word.Y), word.Width, TowerText.DifficultyColor(level, stage), outline,
            UiMetrics.BodyScale);
    }

    private void DrawChestText(in WindowFrame f, in TowerView view, in RectangleF panel, in TowerChestPage page)
    {
        SpriteBatch spriteBatch = f.SpriteBatch;
        BitmapFont font = f.Font;
        int version = GameText.Current.Version;
        ColorRgba outline = UiPalette.TextOutline;
        RectangleF time = TowerWindowLayout.Time(in panel);
        string limit = _time.Get((view.FloorSeconds, version), static k => GameText.Format(
            "tower.window.time", new TextArg("minutes", k.Seconds / 60), new TextArg("seconds", DurationTextFormatter.ClockPart(k.Seconds % 60))));
        UiText.DrawTruncatedOutlinedString(spriteBatch, font, limit, new Vector2(time.X, time.Y), time.Width, UiPalette.TextMuted, outline, UiMetrics.BodyScale);

        RectangleF chest = TowerWindowLayout.Chest(in panel);
        float x = chest.X + UiMetrics.CardInset;
        float width = chest.Width - (UiMetrics.CardInset * 2f);
        if (this.IsTaken(in view))
        {
            RectangleF middle = new(x, chest.Y, width, chest.Height);
            UiText.DrawCenteredTruncatedText(spriteBatch, font, GameText.Get("tower.window.taken"), in middle, width, UiPalette.SuccessText, outline, UiMetrics.TitleScale);
            return;
        }

        bool hasChest = page.ChestFloor == this.Chosen;
        string heading = hasChest
            ? GameText.Get("tower.window.chest")
            : _drawnLine.Get((-page.ChestFloor, version), static k => GameText.Format("tower.window.next_chest", TextArg.Ungrouped("floor", -k.Value)));
        UiText.DrawTruncatedOutlinedString(spriteBatch, font, heading, new Vector2(x, chest.Y + 8f), width, UiPalette.TextWarm, outline, UiMetrics.BodyScale);
        // The gold of this floor stands on the card's foot, apart from the chest that may be another floor's.
        float money = MoneyText.Measure(f.Skin, font, page.Gold);
        Vector2 at = new(MathF.Floor(chest.Right - UiMetrics.CardInset - money), chest.Bottom - 16f);
        UiText.DrawTruncatedOutlinedString(
            spriteBatch, font, GameText.Get("tower.window.pays"), new Vector2(x, chest.Bottom - 24f), width - money - UiMetrics.Space3, UiPalette.TextPrimary, outline,
            UiMetrics.BodyScale);
        MoneyText.DrawSign(spriteBatch, f.Skin, at, diamond: false);
        MoneyText.DrawText(spriteBatch, f.Skin, font, page.Gold, at, diamond: false);

        float drawnTop = TowerWindowLayout.CellsTop;
        if (!page.Sure.IsEmpty)
        {
            UiText.DrawTruncatedOutlinedString(
                spriteBatch, font, GameText.Get("tower.window.sure"), new Vector2(x, chest.Y + drawnTop - 16f), width, UiPalette.DiamondText, outline, UiMetrics.CaptionScale);
            drawnTop = TowerWindowLayout.DrawnBelowSureTop;
        }

        string drawn = _sureLine.Get((page.Picks, version), static k => GameText.Format("tower.window.picks", TextArg.Ungrouped("count", k.Value)));
        UiText.DrawTruncatedOutlinedString(spriteBatch, font, drawn, new Vector2(x, chest.Y + drawnTop - 16f), width, UiPalette.TextMuted, outline, UiMetrics.CaptionScale);
    }

    private void DrawWaitingText(in WindowFrame f, in TowerView view, in RectangleF panel, bool pointerDown)
    {
        if (!view.HasWaiting)
        {
            return;
        }

        SpriteBatch spriteBatch = f.SpriteBatch;
        BitmapFont font = f.Font;
        RectangleF waiting = TowerWindowLayout.Waiting(in panel);
        float x = waiting.X + UiMetrics.CardInset;
        UiText.DrawTruncatedOutlinedString(
            spriteBatch, font, GameText.Get("tower.window.waiting"), new Vector2(x, waiting.Y + 10f), waiting.Width - 24f, UiPalette.TextWarm, UiPalette.TextOutline, UiMetrics.BodyScale);
        float after = x + (WaitingCells * (ItemCell.Small + ItemCell.Gap)) + UiMetrics.Space2;
        int more = view.Waiting.Length - WaitingCells;
        if (more > 0)
        {
            string text = _more.Get((more, GameText.Current.Version), static k => GameText.Format("tower.window.more", TextArg.Ungrouped("count", k.Value)));
            UiText.DrawTruncatedOutlinedString(spriteBatch, font, text, new Vector2(after, waiting.Y + 38f), 40f, UiPalette.TextMuted, UiPalette.TextOutline, UiMetrics.BodyScale);
        }

        if (view.WaitingGold > 0)
        {
            Vector2 at = new(after, waiting.Y + 66f);
            MoneyText.DrawSign(spriteBatch, f.Skin, at, diamond: false);
            MoneyText.DrawText(spriteBatch, f.Skin, font, view.WaitingGold, at, diamond: false);
        }

        RectangleF claim = TowerWindowLayout.Claim(in panel);
        UiButton.DrawLabel(spriteBatch, font, GameText.Get("tower.window.take"), in claim, UiButton.Resolve(in claim, f.Mouse, pointerDown), UiMetrics.BodyScale);
    }

    private void DrawClimbText(in WindowFrame f, in TowerView view, in RectangleF panel, bool pointerDown)
    {
        SpriteBatch spriteBatch = f.SpriteBatch;
        BitmapFont font = f.Font;
        int version = GameText.Current.Version;
        bool open = TowerRules.CanStartAt(this.Chosen, view.HighestFloor);
        RectangleF climb = TowerWindowLayout.Climb(in panel);
        string label = open
            ? _climb.Get((this.Chosen, version), static k => GameText.Format("tower.window.climb", TextArg.Ungrouped("floor", k.Value)))
            : GameText.Get("tower.window.climb_off");
        UiButton.DrawLabel(spriteBatch, font, label, in climb, UiButton.Resolve(in climb, f.Mouse, pointerDown, open));
        RectangleF line = TowerWindowLayout.Reason(in panel);
        string? reason = view.Error != TowerError.None ? GameText.Get(TowerText.ErrorKey(view.Error))
            : open ? null
            : (this.Chosen - 1) % TowerRules.ChestFloors != 0 ? GameText.Get("tower.window.not_start")
            : _reason.Get((this.Chosen - 1, version), static k => GameText.Format("tower.window.locked", TextArg.Ungrouped("floor", k.Value)));
        if (reason is not null)
        {
            UiText.DrawCenteredTruncatedText(spriteBatch, font, reason, in line, line.Width, UiPalette.TextWarm, UiPalette.TextOutline, UiMetrics.CaptionScale);
        }
    }

    private void DrawCard(in WindowFrame f)
    {
        for (int i = 0; i < _cellCount; i++)
        {
            RectangleF cell = _cells[i].Rect;
            if (f.Mouse is { } point && cell.Contains(point))
            {
                ItemSlot slot = new(_cells[i].Id, _cells[i].Count);
                _card.Render(f.CardSurface, in slot, in cell);
                return;
            }
        }

        _card.Hide();
    }

    private ItemCellState State(int index) => ItemCellState.OfStack(_inventory.Items.Rules, _cells[index].Id, _cells[index].Count);
}
