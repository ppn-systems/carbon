// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Codex;

/// <summary>Responsive geometry layout for the 4-tab <c>[J]</c> Codex &amp; Cosmetic Wardrobe modal (ADR-079).</summary>
internal readonly struct CodexModalLayout
{
    public const float BaseWindowW = 940f;
    public const float BaseWindowH = 590f;
    public const float HeaderH = 44f;
    public const float TabBarH = 34f;
    public const int BestiaryVisibleRows = 12;
    public const int BiomeColumns = 4;
    public const int CompendiumColumns = 8;
    public const int CompendiumVisibleRows = 9;

    private CodexModalLayout(float ox, float oy, float scale)
    {
        this.Scale = scale;
        this.Window = new RectangleF(ox, oy, MathF.Round(BaseWindowW * scale), MathF.Round(BaseWindowH * scale));
        float pad = MathF.Round(16f * scale);
        float hdrH = MathF.Round(HeaderH * scale);
        float tabH = MathF.Round(TabBarH * scale);
        RectangleF window = this.Window;
        this.CloseButton = UiWindowFrame.CloseRect(in window, scale);

        float tabY = oy + hdrH + MathF.Round(6f * scale);
        float tabAreaW = this.Window.Width - (pad * 2f);
        float tabGap = MathF.Round(8f * scale);
        float singleTabW = MathF.Floor((tabAreaW - (tabGap * 3f)) / 4f);
        this.TabBestiary = new RectangleF(ox + pad, tabY, singleTabW, tabH);
        this.TabBiomes = new RectangleF(this.TabBestiary.Right + tabGap, tabY, singleTabW, tabH);
        this.TabCompendium = new RectangleF(this.TabBiomes.Right + tabGap, tabY, singleTabW, tabH);
        this.TabAchievements = new RectangleF(this.TabCompendium.Right + tabGap, tabY, singleTabW, tabH);

        float bodyY = tabY + tabH + MathF.Round(12f * scale);
        float bodyH = this.Window.Bottom - pad - bodyY;
        float leftW = MathF.Round(360f * scale);
        float paneGap = MathF.Round(14f * scale);
        this.LeftPane = new RectangleF(ox + pad, bodyY, leftW, bodyH);
        this.RightPane = new RectangleF(this.LeftPane.Right + paneGap, bodyY, this.Window.Right - pad - (this.LeftPane.Right + paneGap), bodyH);
    }

    public float Scale { get; }
    public RectangleF Window { get; }
    public RectangleF CloseButton { get; }
    public RectangleF TabBestiary { get; }
    public RectangleF TabBiomes { get; }
    public RectangleF TabCompendium { get; }
    public RectangleF TabAchievements { get; }
    public RectangleF LeftPane { get; }
    public RectangleF RightPane { get; }

    public static CodexModalLayout Compute(int viewportWidth, int viewportHeight)
    {
        float maxW = MathF.Max(640f, viewportWidth - 36f);
        float maxH = MathF.Max(460f, viewportHeight - 36f);
        float scale = MathF.Min(1f, MathF.Min(maxW / BaseWindowW, maxH / BaseWindowH));
        float w = MathF.Round(BaseWindowW * scale);
        float h = MathF.Round(BaseWindowH * scale);
        float ox = MathF.Floor((viewportWidth - w) * 0.5f);
        float oy = MathF.Floor((viewportHeight - h) * 0.5f);
        return new CodexModalLayout(ox, oy, scale);
    }

    public static bool Contains(Vector2 mousePos, int viewportWidth, int viewportHeight) =>
        Compute(viewportWidth, viewportHeight).Window.Contains(mousePos);

    public static bool HitClose(Vector2 mousePos, int viewportWidth, int viewportHeight) =>
        Compute(viewportWidth, viewportHeight).CloseButton.Contains(mousePos);

    public RectangleF GetTabRect(CodexModalTab tab) =>
        tab switch
        {
            CodexModalTab.Bestiary => this.TabBestiary,
            CodexModalTab.Biomes => this.TabBiomes,
            CodexModalTab.Compendium => this.TabCompendium,
            CodexModalTab.Achievements => this.TabAchievements,
            _ => this.TabBestiary,
        };

    public RectangleF GetFilterChipRect(int index)
    {
        float s = this.Scale;
        float pad = MathF.Round(8f * s);
        float gap = MathF.Round(5f * s);
        float w = MathF.Floor((this.LeftPane.Width - (pad * 2f) - (gap * 3f)) / 4f);
        return new RectangleF(this.LeftPane.X + pad + (index * (w + gap)), this.LeftPane.Y + pad, w, MathF.Round(24f * s));
    }

    public RectangleF GetBestiaryRowRect(int visibleIndex)
    {
        float s = this.Scale;
        float pad = MathF.Round(8f * s);
        float startY = this.LeftPane.Y + MathF.Round(40f * s);
        float rowH = MathF.Round(34f * s);
        float gap = MathF.Round(3f * s);
        return new RectangleF(this.LeftPane.X + pad, startY + (visibleIndex * (rowH + gap)), this.LeftPane.Width - (pad * 2f) - MathF.Round(10f * s), rowH);
    }

    public RectangleF GetBiomeCellRect(int index)
    {
        float s = this.Scale;
        float pad = MathF.Round(10f * s);
        float startY = this.LeftPane.Y + MathF.Round(44f * s);
        float gap = MathF.Round(8f * s);
        float cellW = MathF.Floor((this.LeftPane.Width - (pad * 2f) - (gap * (BiomeColumns - 1))) / BiomeColumns);
        float cellH = MathF.Round(86f * s);
        int col = index % BiomeColumns;
        int row = index / BiomeColumns;
        return new RectangleF(this.LeftPane.X + pad + (col * (cellW + gap)), startY + (row * (cellH + gap)), cellW, cellH);
    }

    /// <summary>Gets the row of achievement group <paramref name="index"/>.</summary>
    public RectangleF GetAchievementGroupRect(int index)
    {
        float s = this.Scale;
        float pad = MathF.Round(8f * s);
        float rowH = MathF.Round(48f * s);
        float gap = MathF.Round(6f * s);
        return new RectangleF(this.LeftPane.X + pad, this.LeftPane.Y + pad + (index * (rowH + gap)), this.LeftPane.Width - (pad * 2f), rowH);
    }

    /// <summary>Gets the button that shows the realm title again.</summary>
    public RectangleF GetNoTitleRect()
    {
        float s = this.Scale;
        float pad = MathF.Round(8f * s);
        float h = MathF.Round(32f * s);
        return new RectangleF(this.LeftPane.X + pad, this.LeftPane.Bottom - pad - h, this.LeftPane.Width - (pad * 2f), h);
    }

    /// <summary>Gets the row of the achievement at <paramref name="index"/> of the selected group.</summary>
    public RectangleF GetAchievementRowRect(int index)
    {
        float s = this.Scale;
        float pad = MathF.Round(8f * s);
        float rowH = MathF.Round(48f * s);
        float gap = MathF.Round(3f * s);
        return new RectangleF(this.RightPane.X + pad, this.RightPane.Y + pad + (index * (rowH + gap)), this.RightPane.Width - (pad * 2f), rowH);
    }

    /// <summary>Gets the button of an achievement row that shows its title.</summary>
    public RectangleF GetUseTitleRect(int index)
    {
        RectangleF row = this.GetAchievementRowRect(index);
        float s = this.Scale;
        float w = MathF.Round(150f * s);
        float h = MathF.Round(30f * s);
        return new RectangleF(row.Right - w - MathF.Round(8f * s), row.Y + MathF.Floor((row.Height - h) * 0.5f), w, h);
    }

    public RectangleF GetCompendiumCellRect(int visibleIndex)
    {
        float s = this.Scale;
        float pad = MathF.Round(8f * s);
        float startY = this.LeftPane.Y + MathF.Round(64f * s);
        float cell = MathF.Round(38f * s);
        float gap = MathF.Round(4f * s);
        int col = visibleIndex % CompendiumColumns;
        int row = visibleIndex / CompendiumColumns;
        return new RectangleF(this.LeftPane.X + pad + (col * (cell + gap)), startY + (row * (cell + gap)), cell, cell);
    }

    /// <summary>Gets the cell of unlocked drop <paramref name="index"/> in the bestiary.</summary>
    public RectangleF GetDropRect(int index)
    {
        float s = this.Scale;
        return new RectangleF(
            this.RightPane.X + MathF.Round(16f * s) + (index * MathF.Round(42f * s)),
            this.RightPane.Y + MathF.Round(346f * s),
            MathF.Round(36f * s),
            MathF.Round(36f * s));
    }

    /// <summary>Gets where the recipe block of the compendium starts.</summary>
    public float RecipeTop => this.RightPane.Bottom - MathF.Round(102f * this.Scale);

    /// <summary>Gets the icon cell of recipe ingredient <paramref name="index"/>, drawn and clicked.</summary>
    public RectangleF GetIngredientRect(int index)
    {
        float s = this.Scale;
        return new RectangleF(
            this.RightPane.X + MathF.Round(16f * s) + (index * MathF.Round(96f * s)),
            this.RecipeTop + MathF.Round(22f * s),
            MathF.Round(36f * s),
            MathF.Round(36f * s));
    }

    /// <summary>Gets the two-line box for the name under ingredient <paramref name="index"/>.</summary>
    public RectangleF GetIngredientNameRect(int index)
    {
        RectangleF cell = this.GetIngredientRect(index);
        float s = this.Scale;
        return new RectangleF(cell.X, cell.Bottom + MathF.Round(2f * s), MathF.Round(92f * s), MathF.Round(32f * s));
    }

    public RectangleF GetBestiaryScrollbarTrack()
    {
        float s = this.Scale;
        float top = this.LeftPane.Y + MathF.Round(40f * s);
        float bottom = this.GetBestiaryRowRect(BestiaryVisibleRows - 1).Bottom;
        return new RectangleF(this.LeftPane.Right - MathF.Round(11f * s), top, MathF.Round(5f * s), MathF.Max(24f, bottom - top));
    }

    public RectangleF GetCompendiumScrollbarTrack()
    {
        float s = this.Scale;
        float top = this.LeftPane.Y + MathF.Round(64f * s);
        float bottom = this.GetCompendiumCellRect((CompendiumColumns * CompendiumVisibleRows) - 1).Bottom;
        return new RectangleF(this.LeftPane.Right - MathF.Round(11f * s), top, MathF.Round(5f * s), MathF.Max(24f, bottom - top));
    }

    public static RectangleF ComputeScrollbarThumb(in RectangleF track, int scrollRow, int visibleRows, int totalRows)
    {
        if (totalRows <= visibleRows)
        {
            return track;
        }

        float thumbH = MathF.Max(18f, MathF.Round(track.Height * ((float)visibleRows / totalRows)));
        int maxScroll = totalRows - visibleRows;
        float t = Math.Clamp((float)scrollRow / maxScroll, 0f, 1f);
        float thumbY = track.Y + MathF.Round((track.Height - thumbH) * t);
        return new RectangleF(track.X, thumbY, track.Width, thumbH);
    }
}
