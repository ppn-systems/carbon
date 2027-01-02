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
using Carbon.App.Rendering.World.Actors.Badges;
using Carbon.App.Hud.ItemCells;
using Carbon.App.Hud.ItemCells.Cards;
using Carbon.App.Hud.ItemCells.Stage;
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
using Carbon.Items.Definitions;
using Carbon.Items.Tower;

namespace Carbon.App.Hud.Activities.Tower;

/// <summary>
/// The Tower Keeper's window (ADR-225 D9): the tower drawn floor over floor, and of the chosen floor the monsters' level
/// beside the hero's own stage, the time, what passing it brings and what waits at the keeper. Everything shown comes from
/// the server's last reply.
/// </summary>
internal sealed class TowerModalWidget
{
    private const int WaitingCells = 5;
    private const int MostBags = 2;
    private const int MostCells = MostBags + WaitingCells;
    private const int FloorsAbove = 8;
    private const int HighestRow = 5;

    // A bag on a tall stage and on the short one; both fill it, so the stage draws the rarity bar at the foot.
    private const float BagSize = 160f;
    private const float SmallBagSize = 88f;

    private readonly ThingStage[] _stages = [new(), new()];
    private readonly uint[] _staged = new uint[MostBags];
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
    private readonly CachedLabel<(int Value, int Version)> _nextChest = new();
    private readonly CachedLabel<(int Value, int Version)> _best = new();
    private readonly CachedLabel<(int Value, int Version)> _climb = new();
    private readonly CachedLabel<(int Value, int Version)> _reason = new();
    private readonly CachedLabel<(int Value, int Version)> _more = new();
    private int _cellCount;
    private int _bagCount;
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
        TowerFloorPay pay = view.HasProgress ? TowerFloorPay.Of(in view, this.Chosen) : default;
        this.Fill(in view, in panel, in pay);

        f.SpriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: f.ScreenProj);
        this.DrawSkin(in f, in view, in panel, pointerDown);
        f.SpriteBatch.End();

        f.Geometry.Begin(f.ScreenProj);
        UiWindowFrame.DrawCloseGlyph(f.Geometry, in panel);
        this.DrawGeometry(in f, in view, in panel);
        f.Geometry.End();

        f.SpriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: f.ScreenProj);
        this.DrawText(in f, in view, in panel, in pay, pointerDown);
        f.SpriteBatch.End();
        this.DrawCard(in f);
    }

    private bool IsTaken(in TowerView view) => this.Chosen <= view.HighestFloor;

    // The cells of the frame: the bags of the chosen floor, then what waits.
    private void Fill(in TowerView view, in RectangleF panel, in TowerFloorPay pay)
    {
        _cellCount = 0;
        _bagCount = 0;
        if (!view.HasProgress)
        {
            return;
        }

        if (!this.IsTaken(in view) && pay.Bag != 0U)
        {
            RectangleF chest = TowerWindowLayout.Chest(in panel, view.HasWaiting);
            _bagCount = pay.GemBag != 0U ? MostBags : 1;
            _cells[_cellCount++] = (TowerWindowLayout.Bag(in chest, 0, _bagCount), pay.Bag, 1);
            if (pay.GemBag != 0U)
            {
                _cells[_cellCount++] = (TowerWindowLayout.Bag(in chest, 1, _bagCount), pay.GemBag, 1);
            }
        }

        if (view.HasWaiting)
        {
            RectangleF waiting = TowerWindowLayout.Waiting(in panel);
            ReadOnlySpan<TowerStackWire> items = view.Waiting.Span;
            for (int i = 0; i < items.Length && i < WaitingCells; i++)
            {
                _cells[_cellCount++] = (TowerWindowLayout.Cell(in waiting, TowerWindowLayout.WaitingTop, i), items[i].ItemId, items[i].Count);
            }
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

        RectangleF chest = TowerWindowLayout.Chest(in panel, view.HasWaiting);
        UiSurface.DrawCard(spriteBatch, skin, in chest);
        RectangleF badge = TowerWindowLayout.Difficulty(in panel);
        ColorRgba strength = this.Strength(out _);
        skin.DrawFill(spriteBatch, in badge, new ColorRgba(strength.R, strength.G, strength.B, 40));
        skin.DrawEdge(spriteBatch, in badge, UiSide.Left, 3f, strength);
        for (int i = 0; i < _bagCount; i++)
        {
            RectangleF stage = _cells[i].Rect;
            ThingStage.DrawWell(spriteBatch, skin, in stage);
        }

        this.DrawMarksToBag(spriteBatch, skin, in view, in panel);
        if (!this.IsTaken(in view))
        {
            skin.DrawFill(spriteBatch, new RectangleF(chest.X + UiMetrics.CardInset, chest.Bottom - 34f, chest.Width - (UiMetrics.CardInset * 2f), 1f), UiPalette.BorderSubtle);
        }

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
        for (int i = _bagCount; i < _cellCount; i++)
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
        this.DrawBags(in f);
        for (int i = _bagCount; i < _cellCount; i++)
        {
            RectangleF cell = _cells[i].Rect;
            ItemCell.DrawIcon(f.Geometry, f.Art, in cell, this.State(i), f.AnimTime, f.Quality);
        }
    }

    private void DrawBags(in WindowFrame f)
    {
        // A bag that takes the place of another swells as it arrives; the flare is kept dim.
        ThingStageStyle style = new(f.Quality, f.Quality, f.ReduceMotion, ReduceFlashes: true);
        for (int i = 0; i < _bagCount; i++)
        {
            if (_staged[i] != _cells[i].Id)
            {
                _staged[i] = _cells[i].Id;
                _stages[i].Arrive(f.AnimTime);
            }

            RectangleF stage = _cells[i].Rect;
            float size = stage.Height > BagSize ? BagSize : SmallBagSize;
            ItemCellState bag = this.State(i);
            _stages[i].DrawThing(f.Geometry, f.Art, in bag, in stage, stage.Center, size, f.AnimTime, in style);
        }
    }

    // Five marks for the five floors up to the next bag: passed ones filled, the chosen one ringed.
    private void DrawMarksToBag(SpriteBatch spriteBatch, NineSliceUiSkin skin, in TowerView view, in RectangleF panel)
    {
        RectangleF chest = TowerWindowLayout.Chest(in panel, view.HasWaiting);
        int first = (this.Chosen - 1) / TowerWindowLayout.Marks * TowerWindowLayout.Marks;
        for (int i = 0; i < TowerWindowLayout.Marks; i++)
        {
            int floor = first + i + 1;
            RectangleF mark = TowerWindowLayout.Mark(in chest, i);
            skin.DrawFill(spriteBatch, in mark, floor <= view.HighestFloor ? UiPalette.Ember : UiPalette.BorderSubtle);
            if (floor == this.Chosen)
            {
                skin.DrawRing(spriteBatch, new RectangleF(mark.X - 3f, mark.Y - 3f, mark.Width + 6f, mark.Height + 6f), ItemCell.RingWidth, UiPalette.TextWarm);
            }
        }
    }

    private void DrawText(in WindowFrame f, in TowerView view, in RectangleF panel, in TowerFloorPay pay, bool pointerDown)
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
        this.DrawChestText(in f, in view, in panel, in pay);
        this.DrawWaitingText(in f, in view, in panel, pointerDown);
        this.DrawClimbText(in f, in view, in panel, pointerDown);
        for (int i = _bagCount; i < _cellCount; i++)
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

        ColorRgba strength = this.Strength(out int stage);
        RectangleF line = TowerWindowLayout.Level(in panel);
        string levels = _level.Get(
            (this.Chosen, stage, version),
            static k => GameText.Format("tower.window.level", TextArg.Ungrouped("level", TowerRules.LevelOf(k.Floor)), TextArg.Ungrouped("stage", k.Stage)));
        UiText.DrawTruncatedOutlinedString(spriteBatch, font, levels, new Vector2(line.X, line.Y), line.Width, UiPalette.TextPrimary, outline, UiMetrics.BodyScale);
        RectangleF badge = TowerWindowLayout.Difficulty(in panel);
        UiText.DrawCenteredTruncatedText(
            spriteBatch, font, GameText.Get(TowerText.DifficultyKey(TowerRules.LevelOf(this.Chosen), stage)), in badge, badge.Width - UiMetrics.Space2, strength, outline,
            UiMetrics.BodyScale);
    }

    private ColorRgba Strength(out int stage)
    {
        stage = _combat.Progression?.Current?.StagePower.GetEquivalentStage(_combat.LocalPlayerPower) ?? 1;
        return TowerText.DifficultyColor(TowerRules.LevelOf(this.Chosen), stage);
    }

    private void DrawChestText(in WindowFrame f, in TowerView view, in RectangleF panel, in TowerFloorPay pay)
    {
        SpriteBatch spriteBatch = f.SpriteBatch;
        BitmapFont font = f.Font;
        int version = GameText.Current.Version;
        ColorRgba outline = UiPalette.TextOutline;
        RectangleF time = TowerWindowLayout.Time(in panel);
        string limit = _time.Get((view.FloorSeconds, version), static k => GameText.Format(
            "tower.window.time", new TextArg("minutes", k.Seconds / 60), new TextArg("seconds", DurationTextFormatter.ClockPart(k.Seconds % 60))));
        UiText.DrawTruncatedOutlinedString(spriteBatch, font, limit, new Vector2(time.X, time.Y), time.Width, UiPalette.TextMuted, outline, UiMetrics.BodyScale);

        RectangleF chest = TowerWindowLayout.Chest(in panel, view.HasWaiting);
        float x = chest.X + UiMetrics.CardInset;
        float width = chest.Width - (UiMetrics.CardInset * 2f);
        if (this.IsTaken(in view))
        {
            RectangleF middle = new(x, chest.Y, width, chest.Height);
            UiText.DrawCenteredTruncatedText(spriteBatch, font, GameText.Get("tower.window.taken"), in middle, width, UiPalette.SuccessText, outline, UiMetrics.TitleScale);
            return;
        }

        bool hasChest = pay.ChestFloor == this.Chosen;
        string heading = hasChest
            ? GameText.Get("tower.window.chest")
            : _nextChest.Get((pay.ChestFloor, version), static k => GameText.Format("tower.window.next_chest", TextArg.Ungrouped("floor", k.Value)));
        UiText.DrawTruncatedOutlinedString(spriteBatch, font, heading, new Vector2(x, chest.Y + 8f), width, UiPalette.TextWarm, outline, UiMetrics.BodyScale);
        for (int i = 0; i < _bagCount; i++)
        {
            RectangleF name = TowerWindowLayout.BagName(in _cells[i].Rect);
            UiText.DrawCenteredTruncatedText(
                spriteBatch, font, _inventory.Items.GetDisplayName(_cells[i].Id), in name, name.Width, ItemRarityColors.GetTitle(this.Rarity(i)), outline, UiMetrics.BodyScale);
        }

        // The gold of this floor stands on the card's foot, apart from the bags that may be another floor's.
        string pays = GameText.Get("tower.window.pays");
        float money = MoneyText.Measure(f.Skin, font, pay.Gold);
        float words = MathF.Min(font.MeasureString(pays).Width * UiMetrics.BodyScale, width - money - UiMetrics.Space2);
        float start = MathF.Floor(chest.Center.X - ((words + UiMetrics.Space2 + money) * 0.5f));
        UiText.DrawTruncatedOutlinedString(spriteBatch, font, pays, new Vector2(start, chest.Bottom - 26f), words + 1f, UiPalette.TextPrimary, outline, UiMetrics.BodyScale);
        Vector2 at = new(MathF.Floor(start + words + UiMetrics.Space2), chest.Bottom - 18f);
        MoneyText.DrawSign(spriteBatch, f.Skin, at, diamond: false);
        MoneyText.DrawText(spriteBatch, f.Skin, font, pay.Gold, at, diamond: false);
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
        string reason = view.Error != TowerError.None ? GameText.Get(TowerText.ErrorKey(view.Error))
            : open ? GameText.Get("tower.window.open_hint")
            : (this.Chosen - 1) % TowerRules.ChestFloors != 0 ? GameText.Get("tower.window.not_start")
            : _reason.Get((this.Chosen - 1, version), static k => GameText.Format("tower.window.locked", TextArg.Ungrouped("floor", k.Value)));
        UiText.DrawCenteredTruncatedText(spriteBatch, font, reason, in line, line.Width, open ? UiPalette.TextMuted : UiPalette.TextWarm, UiPalette.TextOutline, UiMetrics.CaptionScale);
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

    private ItemRarity Rarity(int index) => ItemRarities.Of(_inventory.Items.Rules, _cells[index].Id);

    private ItemCellState State(int index) => ItemCellState.OfStack(_inventory.Items.Rules, _cells[index].Id, _cells[index].Count);
}
