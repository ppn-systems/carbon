// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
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
    public const int CompendiumVisibleRows = 7;
    public const int VanitySlotCount = 4;
    public const int WardrobePickerColumns = 5;
    public const int WardrobePickerVisibleRows = 4;
    public const int WardrobeTitleVisibleRows = 8;

    private CodexModalLayout(float ox, float oy, float scale)
    {
        this.Scale = scale;
        this.Window = new RectangleF(ox, oy, MathF.Round(BaseWindowW * scale), MathF.Round(BaseWindowH * scale));
        float pad = MathF.Round(16f * scale);
        float hdrH = MathF.Round(HeaderH * scale);
        float tabH = MathF.Round(TabBarH * scale);
        float closePx = MathF.Round(26f * scale);
        this.CloseButton = new RectangleF(this.Window.Right - pad - closePx, oy + MathF.Round(9f * scale), closePx, closePx);

        float tabY = oy + hdrH + MathF.Round(6f * scale);
        float tabAreaW = this.Window.Width - (pad * 2f);
        float tabGap = MathF.Round(8f * scale);
        float singleTabW = MathF.Floor((tabAreaW - (tabGap * 3f)) / 4f);
        this.TabBestiary = new RectangleF(ox + pad, tabY, singleTabW, tabH);
        this.TabBiomes = new RectangleF(this.TabBestiary.Right + tabGap, tabY, singleTabW, tabH);
        this.TabCompendium = new RectangleF(this.TabBiomes.Right + tabGap, tabY, singleTabW, tabH);
        this.TabWardrobe = new RectangleF(this.TabCompendium.Right + tabGap, tabY, singleTabW, tabH);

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
    public RectangleF TabWardrobe { get; }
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
            CodexModalTab.Wardrobe => this.TabWardrobe,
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
        return new RectangleF(this.LeftPane.X + pad, startY + (visibleIndex * (rowH + gap)), this.LeftPane.Width - (pad * 2f), rowH);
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

    public RectangleF GetCompendiumCellRect(int visibleIndex)
    {
        float s = this.Scale;
        float pad = MathF.Round(10f * s);
        float startY = this.LeftPane.Y + MathF.Round(34f * s);
        float cell = MathF.Round(38f * s);
        float gap = MathF.Round(5f * s);
        int col = visibleIndex % CompendiumColumns;
        int row = visibleIndex / CompendiumColumns;
        return new RectangleF(this.LeftPane.X + pad + (col * (cell + gap)), startY + (row * (cell + gap)), cell, cell);
    }

    public RectangleF GetWardrobeSlotRect(int slotIndex)
    {
        float s = this.Scale;
        float pad = MathF.Round(10f * s);
        float startY = this.LeftPane.Y + MathF.Round(208f * s);
        float gap = MathF.Round(8f * s);
        float w = MathF.Floor((this.LeftPane.Width - (pad * 2f) - (gap * 3f)) / VanitySlotCount);
        return new RectangleF(this.LeftPane.X + pad + (slotIndex * (w + gap)), startY, w, MathF.Round(50f * s));
    }

    public RectangleF GetWardrobePickerCellRect(int visibleIndex)
    {
        float s = this.Scale;
        float pad = MathF.Round(10f * s);
        float startY = this.LeftPane.Y + MathF.Round(270f * s);
        float cell = MathF.Round(40f * s);
        float gap = MathF.Round(6f * s);
        int col = visibleIndex % WardrobePickerColumns;
        int row = visibleIndex / WardrobePickerColumns;
        return new RectangleF(this.LeftPane.X + pad + (col * (cell + gap)), startY + (row * (cell + gap)), cell, cell);
    }

    public RectangleF GetWardrobeTitleRowRect(int visibleIndex)
    {
        float s = this.Scale;
        float pad = MathF.Round(12f * s);
        float startY = this.RightPane.Y + MathF.Round(38f * s);
        float rowH = MathF.Round(48f * s);
        float gap = MathF.Round(5f * s);
        return new RectangleF(this.RightPane.X + pad, startY + (visibleIndex * (rowH + gap)), this.RightPane.Width - (pad * 2f), rowH);
    }
}
