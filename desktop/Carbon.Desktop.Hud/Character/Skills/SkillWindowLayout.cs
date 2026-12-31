// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Character.Skills;

/// <summary>
/// Where the parts of both skill windows stand: the wall of skills, the page of the chosen one beside it and, in the
/// skill window, the strip of the bar under both.
/// </summary>
internal readonly struct SkillWindowLayout
{
    internal const float WallWidth = 400f;
    internal const float Cell = 72f;
    internal const float CellPitch = 76f;
    internal const int Columns = 5;
    internal const float StripHeight = 58f;
    internal const float SlotSize = 40f;
    internal const float RowHeight = 20f;

    private const float Edge = 12f;
    private const float ActiveTop = 8f;
    private const float PassiveTop = 190f;
    private const float HeaderHeight = 22f;

    private readonly bool _strip;

    private SkillWindowLayout(in PlayerModalLayout window, bool strip)
    {
        this.Window = window;
        _strip = strip;
    }

    public PlayerModalLayout Window { get; }

    public float Scale => this.Window.Scale;

    public RectangleF Wall => new(this.Window.ContentX, this.Window.ContentY, this.Units(WallWidth), this.BodyHeight);

    public RectangleF Page
    {
        get
        {
            float left = this.Wall.Right + this.Units(UiMetrics.WindowCardGap);
            return new RectangleF(left, this.Window.ContentY, this.Window.ContentX + this.Window.ContentW - left, this.BodyHeight);
        }
    }

    public RectangleF Strip => new(
        this.Window.ContentX, this.Window.ContentY + this.Window.ContentH - this.Units(StripHeight), this.Window.ContentW, this.Units(StripHeight));

    private float BodyHeight => _strip ? this.Window.ContentH - this.Units(StripHeight + UiMetrics.WindowCardGap) : this.Window.ContentH;

    public static SkillWindowLayout For(int viewportWidth, int viewportHeight, bool strip) =>
        new(PlayerModalTabs.ComputeSkillsLayout(viewportWidth, viewportHeight), strip);

    public float Units(float units) => MathF.Round(units * this.Scale);

    public RectangleF SectionTitle(bool passive)
    {
        RectangleF wall = this.Wall;
        return new RectangleF(wall.X + this.Units(Edge), wall.Y + this.Units(passive ? PassiveTop : ActiveTop), wall.Width - this.Units(Edge * 2f), this.Units(HeaderHeight));
    }

    /// <summary>Gets the cell of the <paramref name="index"/>th active or passive skill.</summary>
    public RectangleF SkillCell(bool passive, int index)
    {
        RectangleF title = this.SectionTitle(passive);
        float size = this.Units(Cell);
        return new RectangleF(
            title.X + (index % Columns * this.Units(CellPitch)), title.Bottom + (index / Columns * this.Units(CellPitch)), size, size);
    }

    public RectangleF Well => this.OnPage(Edge, Edge, 96f, 96f);

    public RectangleF Name => this.OnPageTo(120f, Edge, 44f);

    public RectangleF Kind => this.OnPageTo(120f, 58f, 18f);

    public RectangleF Ranks => this.OnPageTo(120f, 84f, 10f);

    public RectangleF Fact(int row) => this.OnPageTo(Edge, 116f + (row * RowHeight), RowHeight);

    public RectangleF Summary => this.OnPageTo(Edge, 240f, 34f);

    /// <summary>Gets a row of the block under the summary: what the next rank asks for, or the training under way.</summary>
    public RectangleF Need(int row) => this.OnPageTo(Edge, 282f + (row * 19f), 19f);

    public RectangleF DrillGauge => this.OnPageTo(Edge, 308f, 8f);

    public RectangleF TrainButton => this.Foot(Edge, 112f);

    /// <summary>Gets the room right of the train button, for why it is off.</summary>
    public RectangleF Reason
    {
        get
        {
            RectangleF button = this.TrainButton;
            float left = button.Right + this.Units(UiMetrics.Space2);
            return new RectangleF(left, button.Y, this.Page.Right - this.Units(Edge) - left, button.Height);
        }
    }

    public RectangleF CancelButton
    {
        get
        {
            RectangleF foot = this.Foot(Edge, 100f);
            return new RectangleF(this.Page.Right - this.Units(Edge) - foot.Width, foot.Y, foot.Width, foot.Height);
        }
    }

    public RectangleF SkipButton
    {
        get
        {
            RectangleF cancel = this.CancelButton;
            float left = this.Page.X + this.Units(Edge);
            return new RectangleF(left, cancel.Y, cancel.X - this.Units(UiMetrics.Space2) - left, cancel.Height);
        }
    }

    public RectangleF BarSlot(int slot)
    {
        RectangleF strip = this.Strip;
        float size = SkillGlyphRenderer.SlotPixels(SlotSize, this.Scale);
        float gap = this.Units(UiMetrics.Space1);
        float left = strip.Right - this.Units(UiMetrics.Space2) - ((HudBarLayout.SkillBarSlotCount * (size + gap)) - gap);
        return new RectangleF(left + (slot * (size + gap)), strip.Y + MathF.Round((strip.Height - size) * 0.5f), size, size);
    }

    private RectangleF OnPage(float x, float y, float width, float height)
    {
        RectangleF page = this.Page;
        return new RectangleF(page.X + this.Units(x), page.Y + this.Units(y), this.Units(width), this.Units(height));
    }

    // From x to the page's right edge.
    private RectangleF OnPageTo(float x, float y, float height)
    {
        RectangleF page = this.Page;
        float left = page.X + this.Units(x);
        return new RectangleF(left, page.Y + this.Units(y), page.Right - this.Units(Edge) - left, this.Units(height));
    }

    private RectangleF Foot(float x, float width)
    {
        RectangleF page = this.Page;
        float height = this.Units(30f);
        return new RectangleF(page.X + this.Units(x), page.Bottom - this.Units(Edge) - height, this.Units(width), height);
    }
}
