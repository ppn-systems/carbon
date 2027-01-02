// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.App.Abstractions.Localization;
using Carbon.App.Abstractions.Localization.Text;
using Carbon.App.Abstractions.Configuration.Settings;
using Carbon.App.Abstractions.World.Ports;
using Carbon.App.Abstractions.World.Views;
using Carbon.App.Hud.ItemCells;
using Carbon.App.Ui.Fonts;
using Carbon.App.Ui.Skin;
using Carbon.App.VectorArt;
using Carbon.Contracts.Adventures.Towers;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Catalog;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Items.Tower;

namespace Carbon.App.Hud.Activities.Tower;

/// <summary>
/// What a floor of the challenge tower just paid (ADR-225), under the run display while the rest lasts: the items pop in one
/// after another, a fifth floor opens its chest, the gem bag of a tenth stands in its own light. The fight that follows takes it away.
/// </summary>
internal sealed class TowerFloorBanner
{
    public const float Width = 440f;
    public const float Height = 128f;
    public const float Gap = 6f;

    /// <summary>Seconds before the first item shows.</summary>
    public const float FirstAfter = 0.35f;

    /// <summary>Seconds between one item and the next.</summary>
    public const float Between = 0.18f;

    private const float PopSeconds = 0.22f;
    private const float PopSwell = 0.4f;
    private const float TitleY = 8f;
    private const float CellsY = 40f;
    private const float FootY = 94f;

    private static readonly ColorRgba s_wood = new(120, 78, 42, 255);
    private static readonly ColorRgba s_woodDark = new(82, 52, 30, 255);
    private static readonly ColorRgba s_iron = new(206, 178, 112, 255);
    private static readonly ColorRgba s_light = new(255, 232, 160, 255);
    private static readonly ColorRgba s_gemLight = new(150, 232, 255, 255);

    private readonly CachedText _title = new();
    private int _serial;
    private float _since;
    private float _age;

    /// <summary>Gets or sets the ReduceMotion setting: everything shows at once and stands still.</summary>
    public bool ReduceMotion { get; set; }

    /// <summary>Gets whether the floor just passed has its pay to show.</summary>
    public static bool Shows(in TowerView view) => view.Phase == TowerPhase.Break && view.PaySerial > 0 && view.PaidFloor == view.Floor;

    public static RectangleF Box(int viewportWidth, float top) => new(MathF.Floor((viewportWidth - Width) * 0.5f), top, Width, Height);

    /// <summary>Gets the cell of item <paramref name="index"/> of <paramref name="count"/>, the row centred.</summary>
    public static RectangleF Cell(in RectangleF box, int index, int count)
    {
        float side = ItemCell.Side(ItemCellSize.Medium);
        float row = (count * side) + ((count - 1) * ItemCell.Gap);
        return new RectangleF(MathF.Floor(box.X + ((box.Width - row) * 0.5f)) + (index * (side + ItemCell.Gap)), box.Y + CellsY, side, side);
    }

    /// <summary>Advances the banner to <paramref name="time"/>, a clock in seconds that only goes on.</summary>
    public void Follow(in TowerView view, float time)
    {
        if (view.PaySerial != _serial)
        {
            _serial = view.PaySerial;
            _since = time;
        }

        _age = this.ReduceMotion ? float.MaxValue : time - _since;
    }

    public void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, in TowerView view, IWorldInventoryView inventory, int viewportWidth, float top)
    {
        ArgumentNullException.ThrowIfNull(spriteBatch);
        ArgumentNullException.ThrowIfNull(skin);
        ArgumentNullException.ThrowIfNull(inventory);
        if (!Shows(in view))
        {
            return;
        }

        RectangleF box = Box(viewportWidth, top);
        skin.DrawFill(spriteBatch, in box, UiPalette.GlassWindow);
        skin.DrawOutline(spriteBatch, in box, UiPalette.Hairline);
        RectangleF line = new(box.X, box.Y, box.Width, 2f);
        skin.DrawFill(spriteBatch, in line, UiPalette.BorderActive);
        ReadOnlySpan<TowerStackWire> items = view.Paid.Span;
        for (int i = 0; i < items.Length && this.IsOut(i); i++)
        {
            RectangleF cell = Cell(in box, i, items.Length);
            ItemCell.Draw(spriteBatch, skin, in cell, ItemCellState.OfStack(inventory.Items.Rules, items[i].ItemId, items[i].Count));
        }
    }

    public void DrawGeometry(GeometryBatch batch, IVectorArtLibrary? art, float animTime, in TowerView view, IWorldInventoryView inventory, GraphicsQuality quality, in RectangleF box)
    {
        ArgumentNullException.ThrowIfNull(batch);
        ArgumentNullException.ThrowIfNull(inventory);
        if (!Shows(in view))
        {
            return;
        }

        if (TowerRules.IsBossFloor(view.PaidFloor))
        {
            this.DrawChest(batch, new Vector2(box.X + 14f, box.Y + 8f));
        }

        ItemRules rules = inventory.Items.Rules;
        ReadOnlySpan<TowerStackWire> items = view.Paid.Span;
        for (int i = 0; i < items.Length && this.IsOut(i); i++)
        {
            RectangleF cell = Cell(in box, i, items.Length);
            // A tenth floor pays its gem bag after its bag (ADR-230 D4).
            if (i > 0 && TowerRules.HasSureGem(view.PaidFloor))
            {
                this.DrawGemLight(batch, in cell);
            }

            ItemCellState state = ItemCellState.OfStack(rules, items[i].ItemId, items[i].Count);
            ItemCell.DrawIcon(batch, art, in cell, state, animTime, quality, this.Swell(i));
        }
    }

    public void DrawText(SpriteBatch spriteBatch, NineSliceUiSkin skin, GameFontSet fonts, in TowerView view, IWorldInventoryView inventory, in RectangleF box)
    {
        ArgumentNullException.ThrowIfNull(spriteBatch);
        ArgumentNullException.ThrowIfNull(inventory);
        if (!Shows(in view))
        {
            return;
        }

        BitmapFont font = fonts.Ui;
        ColorRgba outline = UiPalette.TextOutline;
        string title = _title.Format("tower.paid.title", TextArg.Ungrouped("floor", view.PaidFloor));
        RectangleF head = new(box.X + 44f, box.Y + TitleY, box.Width - 88f, 24f);
        UiText.DrawCenteredTruncatedText(spriteBatch, font, title, in head, head.Width, UiPalette.TextWarm, outline, UiMetrics.TitleScale);
        ReadOnlySpan<TowerStackWire> items = view.Paid.Span;
        for (int i = 0; i < items.Length && this.IsOut(i); i++)
        {
            RectangleF cell = Cell(in box, i, items.Length);
            ItemCell.DrawText(spriteBatch, skin, fonts, in cell, ItemCellState.OfStack(inventory.Items.Rules, items[i].ItemId, items[i].Count));
        }

        // A floor pays only the first time it is passed, so every pay is a new highest floor.
        RectangleF best = new(box.X + 10f, box.Y + FootY, (box.Width * 0.5f) - 10f, 24f);
        UiText.DrawCenteredTruncatedText(spriteBatch, font, GameText.Get(view.PaidIsHeld ? "tower.paid.held" : "tower.paid.best"), in best, best.Width, view.PaidIsHeld ? UiPalette.TextWarm : UiPalette.SuccessText, outline, UiMetrics.BodyScale);
        if (view.PaidGold > 0)
        {
            float width = Ui.Controls.Text.MoneyText.Measure(skin, font, view.PaidGold);
            Vector2 at = new(MathF.Floor(box.X + (box.Width * 0.75f) - (width * 0.5f)), box.Y + FootY + 12f);
            Ui.Controls.Text.MoneyText.DrawSign(spriteBatch, skin, at, diamond: false);
            Ui.Controls.Text.MoneyText.DrawText(spriteBatch, skin, font, view.PaidGold, at, diamond: false);
        }
    }

    private bool IsOut(int index) => _age >= FirstAfter + (index * Between);

    // A cell arrives large and settles.
    private float Swell(int index)
    {
        float t = Math.Clamp((_age - FirstAfter - (index * Between)) / PopSeconds, 0f, 1f);
        return 1f + (PopSwell * (1f - UiMotion.EaseOutCubic(t)));
    }

    // Rings of light that open round a gem and breathe.
    private void DrawGemLight(GeometryBatch batch, in RectangleF cell)
    {
        float breath = this.ReduceMotion ? 0.5f : (MathF.Sin(_age * 4f) * 0.5f) + 0.5f;
        float turn = this.ReduceMotion ? 0.4f : _age * 0.8f;
        Vector2 centre = cell.Center;
        for (int ray = 0; ray < 8; ray++)
        {
            (float sin, float cos) = MathF.SinCos(turn + (ray * MathF.Tau / 8f));
            for (int step = 0; step < 3; step++)
            {
                float reach = (cell.Width * 0.62f) + (step * 7f) + (breath * 3f);
                float size = 5f - step;
                batch.FillRectangle(
                    new RectangleF(MathF.Round(centre.X + (cos * reach) - (size * 0.5f)), MathF.Round(centre.Y + (sin * reach) - (size * 0.5f)), size, size),
                    s_gemLight.WithAlphaFactor(0.9f - (step * 0.25f)));
            }
        }

        for (int ring = 1; ring <= 3; ring++)
        {
            float grow = (ring * 2f) + (breath * 2f);
            ColorRgba color = s_gemLight.WithAlphaFactor(0.75f / ring);
            float x = cell.X - grow;
            float y = cell.Y - grow;
            float w = cell.Width + (grow * 2f);
            float h = cell.Height + (grow * 2f);
            batch.FillRectangle(new RectangleF(x, y, w, 2f), color);
            batch.FillRectangle(new RectangleF(x, y + h - 2f, w, 2f), color);
            batch.FillRectangle(new RectangleF(x, y + 2f, 2f, h - 4f), color);
            batch.FillRectangle(new RectangleF(x + w - 2f, y + 2f, 2f, h - 4f), color);
        }
    }

    // A chest in square cells: shut, then its lid lifts and light stands in it.
    private void DrawChest(GeometryBatch batch, Vector2 at)
    {
        float open = Math.Clamp((_age - 0.15f) / 0.25f, 0f, 1f);
        float lift = MathF.Round(6f * UiMotion.EaseOutBack(open));
        if (open > 0f)
        {
            batch.FillRectangle(new RectangleF(at.X + 2f, at.Y + 10f - lift, 22f, lift), s_light.WithAlphaFactor(0.85f));
        }

        batch.FillRectangle(new RectangleF(at.X, at.Y + 4f - lift, 26f, 7f), s_wood);
        batch.FillRectangle(new RectangleF(at.X, at.Y + 9f - lift, 26f, 2f), s_iron);
        batch.FillRectangle(new RectangleF(at.X, at.Y + 11f, 26f, 13f), s_woodDark);
        batch.FillRectangle(new RectangleF(at.X, at.Y + 11f, 26f, 2f), s_iron);
        batch.FillRectangle(new RectangleF(at.X + 11f, at.Y + 13f, 4f, 5f), s_iron);
    }
}
