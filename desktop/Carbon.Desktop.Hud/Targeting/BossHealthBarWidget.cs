// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Entities;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Hud.Vitals;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;

namespace Carbon.Desktop.Hud.Targeting;

/// <summary>
/// Wide top-centre boss health bar. Shown for a targeted boss or the nearest living boss in view, it replaces the small
/// target card. Its fill takes the boss's visual phase colour (violet, amber, crimson; <see cref="BossPhase"/>) and notches
/// mark the phase boundaries. Cosmetic only: it reads replicated health.
/// </summary>
internal sealed class BossHealthBarWidget
{
    /// <summary>Distance in world units within which an untargeted boss still gets the bar.</summary>
    private const float SightRange = 640f;

    private const float BarW = 560f;
    private const float PanelH = 58f;
    private const float BarH = 16f;

    private static readonly ColorRgba s_phaseOne = new(136, 76, 200, 255);
    private static readonly ColorRgba s_phaseTwo = new(222, 130, 24, 255);
    private static readonly ColorRgba s_phaseThree = new(214, 36, 40, 255);

    private RemoteEntityView _boss;
    private bool _visible;
    private int _phase;
    private float _shownRatio = 1f;
    private float _lastTime;

    /// <summary>Gets or sets where the bar starts this frame.</summary>
    public float Top { get; set; } = HudTopStack.TargetTop;

    /// <summary>Gets the bar's place in the top stack.</summary>
    public TopCard Card => _visible ? new TopCard(BarW, PanelH) : default;

    /// <summary>Gets whether the bar is visible this frame.</summary>
    public bool IsVisible => _visible;

    /// <summary>Gets the display colour of a boss phase (1 to 3); other values use the first phase colour.</summary>
    /// <param name="phase">The phase number from <see cref="BossPhase.Resolve"/>.</param>
    /// <returns>The phase colour.</returns>
    public static ColorRgba PhaseColor(int phase) => phase switch
    {
        3 => s_phaseThree,
        2 => s_phaseTwo,
        _ => s_phaseOne,
    };

    /// <summary>Picks the boss to show: the target if it is a boss, else the nearest living boss within sight.</summary>
    /// <param name="world">The world read model.</param>
    /// <param name="target">The currently targeted entity, if any.</param>
    public void Update(IWorldReadModel world, in RemoteEntityView? target)
    {
        _visible = false;
        if (target is { Kind: EntityKind.Monster, Rank: MonsterRank.Boss } t && t.CurrentHealth > 0f)
        {
            _boss = t;
            _visible = true;
        }
        else
        {
            Vector2 player = world.LocalPlayerInterpolatedPosition;
            float best = SightRange * SightRange;
            IReadOnlyList<RemoteEntityView> remotes = world.RemoteEntities;
            for (int i = 0; i < remotes.Count; i++)
            {
                RemoteEntityView r = remotes[i];
                if (r.Kind != EntityKind.Monster || r.Rank != MonsterRank.Boss || r.CurrentHealth <= 0f)
                {
                    continue;
                }

                float d = Vector2.DistanceSquared(player, r.Position);
                if (d < best)
                {
                    best = d;
                    _boss = r;
                    _visible = true;
                }
            }
        }

        if (_visible)
        {
            _phase = BossPhase.Resolve(_boss.Rank, _boss.CurrentHealth, _boss.MaxHealth);
        }
    }

    public void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, int viewportWidth)
    {
        if (!_visible)
        {
            return;
        }

        float x = MathF.Floor((viewportWidth - BarW) * 0.5f);
        skin.DrawPanel(spriteBatch, UiPanelStyle.OrnateHighlight, new RectangleF(x, this.Top, BarW, PanelH), UiPalette.WindowFill, PhaseColor(_phase));
    }

    public void DrawGeometry(GeometryBatch batch, int viewportWidth, float animTime)
    {
        if (!_visible)
        {
            return;
        }

        float dt = Math.Clamp(animTime - _lastTime, 0f, 0.25f);
        _lastTime = animTime;
        float ratio = Math.Clamp(_boss.CurrentHealth / MathF.Max(1f, _boss.MaxHealth), 0f, 1f);
        _shownRatio = ratio >= _shownRatio ? ratio : MathF.Max(ratio, _shownRatio - (dt * 0.35f));

        float panelX = MathF.Floor((viewportWidth - BarW) * 0.5f);
        float x = panelX + 20f;
        float y = this.Top + 32f;
        float w = BarW - 40f;
        ColorRgba color = PhaseColor(_phase);

        batch.FillRectangle(new RectangleF(x - 1f, y - 1f, w + 2f, BarH + 2f), UiPalette.BarRim);
        batch.FillRectangle(new RectangleF(x, y, w, BarH), UiPalette.SlotFill);
        if (_shownRatio > ratio + 0.004f)
        {
            batch.FillRectangle(new RectangleF(x, y, w * _shownRatio, BarH), UiPalette.BorderActive);
        }

        if (ratio > 0.004f)
        {
            batch.FillRectangle(new RectangleF(x, y, w * ratio, BarH), color);
            batch.FillRectangle(new RectangleF(x, y, w * ratio, 3f), UiPalette.BarHighlight);
            batch.FillRectangle(new RectangleF(x, y + (BarH * 0.58f), w * ratio, BarH * 0.42f), new ColorRgba(20, 0, 4, 90));
        }

        // Phase boundaries (70% and the enrage threshold).
        ColorRgba tick = new(230, 226, 214, 170);
        batch.FillRectangle(new RectangleF(MathF.Floor(x + (w * BossPhase.SecondPhaseFraction)), y - 2f, 1f, BarH + 4f), tick);
        batch.FillRectangle(new RectangleF(MathF.Floor(x + (w * BossEnrage.HealthFraction)), y - 2f, 1f, BarH + 4f), tick);
    }

    public void DrawText(SpriteBatch spriteBatch, GameFontSet fonts, int viewportWidth)
    {
        if (!_visible)
        {
            return;
        }

        float panelX = MathF.Floor((viewportWidth - BarW) * 0.5f);
        ColorRgba outline = UiPalette.TextOutline;
        string name = string.IsNullOrEmpty(_boss.Name) ? GameText.Get("monster.rank.boss") : _boss.Name;
        NineSliceUiSkin.DrawCenteredText(spriteBatch, fonts.Display, name.AsSpan(), new RectangleF(panelX + 20f, this.Top + 6f, BarW - 40f, 22f), UiPalette.TextWarm, outline, 1f);

        int cur = (int)MathF.Ceiling(_boss.CurrentHealth);
        int max = (int)MathF.Ceiling(MathF.Max(1f, _boss.MaxHealth));
        Span<char> hpBuffer = stackalloc char[24];
        ReadOnlySpan<char> hp = VitalsClusterWidget.FormatCompactRatio(hpBuffer, cur, max);
        NineSliceUiSkin.DrawCenteredText(spriteBatch, fonts.Numeric, hp, new RectangleF(panelX + 20f, this.Top + 32f, BarW - 40f, BarH), UiPalette.TextPrimary, outline, 1f);
    }
}
