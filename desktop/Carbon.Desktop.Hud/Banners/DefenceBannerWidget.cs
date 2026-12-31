// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Adventures.Defence;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Localization.Text;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Hud.Common.Toasts;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Banners;

/// <summary>Top-centre display of a base defence battle: wave, monsters left, guard post and time; then the result.</summary>
internal sealed class DefenceBannerWidget
{
    private const float Width = 420f;
    private const float Height = 64f;

    private readonly CachedLabel<(int, DefencePhase, byte, byte)> _title = new();
    private readonly CachedLabel<(int, DefencePhase, ushort, byte, ushort)> _detail = new();

    /// <summary>Formats the headline of <paramref name="view"/>.</summary>
    internal static string Title(DefenceView view) => view.IsActive
        ? GameText.Format(DefenceText.TitleKey(view.Phase), new TextArg("wave", view.Wave), new TextArg("waves", view.WaveCount))
        : GameText.Get(DefenceText.TitleKey(view.Phase));

    /// <summary>Formats the second line of <paramref name="view"/>.</summary>
    internal static string Detail(DefenceView view) => view.IsActive
        ? GameText.Format(
            "defence.banner.detail",
            new TextArg("monsters", view.MonstersLeft),
            new TextArg("post", view.PostPercent),
            new TextArg("seconds", view.Seconds))
        : GameText.Get("defence.banner.restored");

    /// <summary>Gets or sets where the card starts this frame.</summary>
    public float Top { get; set; } = HudTopStack.TopMargin;

    /// <summary>Gets the card's place in the top stack while <paramref name="view"/> shows.</summary>
    public static TopCard CardOf(DefenceView view) => view.IsVisible ? new TopCard(Width, Height) : default;

    /// <summary>Gets the bottom edge of the banner showing <paramref name="view"/>, or <c>0</c> while it is hidden.</summary>
    public float GetVisibleBottom(DefenceView view) => view.IsVisible ? this.Top + Height : 0f;

    public void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, DefenceView view, int viewportWidth)
    {
        ArgumentNullException.ThrowIfNull(skin);
        if (!view.IsVisible)
        {
            return;
        }

        skin.DrawInset(spriteBatch, this.Box(viewportWidth), UiPalette.WindowFill, UiPalette.BorderActive);
    }

    public void DrawText(SpriteBatch spriteBatch, BitmapFont font, DefenceView view, int viewportWidth)
    {
        if (!view.IsVisible)
        {
            return;
        }

        int language = GameText.Current.Version;
        string title = _title.Get((language, view.Phase, view.Wave, view.WaveCount), static key =>
            Title(new DefenceView(key.Item2, key.Item3, key.Item4, 0, 0, 0)));
        string detail = _detail.Get((language, view.Phase, view.MonstersLeft, view.PostPercent, view.Seconds), static key =>
            Detail(new DefenceView(key.Item2, 0, 0, key.Item3, key.Item4, key.Item5)));
        RectangleF box = this.Box(viewportWidth);
        UiText.DrawCenteredText(spriteBatch, font, title, new RectangleF(box.X, box.Y + 4f, box.Width, 34f), UiPalette.TextWarm, UiPalette.TextOutline, 1.3f);
        UiText.DrawCenteredText(spriteBatch, font, detail, new RectangleF(box.X, box.Y + 36f, box.Width, 22f), UiPalette.TextPrimary, UiPalette.TextOutline, 0.94f);
    }

    private RectangleF Box(int viewportWidth)
    {
        float width = MathF.Min(Width, viewportWidth - 24f);
        return new RectangleF(MathF.Floor((viewportWidth - width) * 0.5f), this.Top, width, Height);
    }
}
