// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Entities.Attacks;
using Carbon.Contracts.Entities.Presence;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Hud.Common.Toasts;
using Carbon.Desktop.Hud.Status.Vitals;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Compiled.Rigs;
using Carbon.Desktop.VectorArt.Interface;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Status.Targeting;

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
    private const float WellSize = 48f;
    private const float WellInset = 5f;
    private const float ContentX = WellInset + WellSize + 10f;
    private const float RightPadding = 8f;
    private const float BarY = 33f;
    private const float TickWidth = 3f;
    private const float TickHeight = 20f;

    private static readonly ColorRgba s_phaseOne = new(136, 76, 200, 255);
    private static readonly ColorRgba s_phaseTwo = new(217, 119, 43, 255);
    private static readonly ColorRgba s_phaseThree = new(200, 50, 60, 255);
    private static readonly ColorRgba s_tick = new(230, 226, 214, 255);
    private static readonly ColorRgba s_shade = new(20, 0, 4, 90);

    private readonly BossBarMotion _motion = new();
    private RemoteEntityView _boss;
    private bool _visible;
    private int _phase;
    private float _shownRatio = 1f;
    private float _lastTime;
    private CompiledVectorRig? _rig;

    /// <summary>Gets or sets where the bar starts this frame.</summary>
    public float Top { get; set; } = HudTopStack.TopMargin;

    /// <summary>Gets the bar's place in the top stack.</summary>
    public TopCard Card => _motion.IsVisible ? new TopCard(BarW, PanelH) : default;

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
    /// <param name="terrain">The land and who stands on it.</param>
    /// <param name="target">The currently targeted entity, if any.</param>
    /// <param name="frameDt">Seconds since the last frame.</param>
    /// <param name="reduceMotion">The ReduceMotion setting: the bar stays in place.</param>
    /// <param name="reduceFlashes">The ReduceFlashes setting: the phase flash is weak.</param>
    /// <param name="art">The art the portrait comes from, if any.</param>
    public void Update(IWorldTerrainView terrain, in RemoteEntityView? target, float frameDt, bool reduceMotion, bool reduceFlashes,
        IVectorArtLibrary? art = null)
    {
        _visible = false;
        if (target is { Kind: EntityKind.Monster, Rank: MonsterRank.Boss } t && t.CurrentHealth > 0f && HasEntered(in t))
        {
            _boss = t;
            _visible = true;
        }
        else
        {
            Vector2 player = terrain.LocalPlayerInterpolatedPosition;
            float best = SightRange * SightRange;
            IReadOnlyList<RemoteEntityView> remotes = terrain.RemoteEntities;
            for (int i = 0; i < remotes.Count; i++)
            {
                RemoteEntityView r = remotes[i];
                if (r.Kind != EntityKind.Monster || r.Rank != MonsterRank.Boss || r.CurrentHealth <= 0f || !HasEntered(in r))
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

        _motion.Step(frameDt, _visible, _boss.NetworkId, _phase, reduceMotion, reduceFlashes);
        _rig = art is not null && art.TryGetMonster(_boss.ArchetypeId, out CompiledVectorRig? rig) ? rig : null;
    }

    // The bar comes in with the boss's roar, not before it (ADR-134).
    private static bool HasEntered(in RemoteEntityView boss) => boss.ArrivalSeconds >= ArrivalBeats.RoarSeconds;

    public void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, int viewportWidth)
    {
        if (!_motion.IsVisible)
        {
            return;
        }

        RectangleF panel = this.Panel(viewportWidth);
        float opacity = _motion.Opacity;
        HudPlate.Draw(spriteBatch, skin, in panel, opacity: opacity);
        skin.DrawFill(spriteBatch, Well(in panel), HudCardColors.Well.WithAlphaFactor(opacity));
    }

    public void DrawGeometry(GeometryBatch batch, IVectorArtLibrary? art, int viewportWidth, float animTime)
    {
        if (!_motion.IsVisible)
        {
            return;
        }

        float dt = Math.Clamp(animTime - _lastTime, 0f, 0.25f);
        _lastTime = animTime;
        float ratio = Math.Clamp(_boss.CurrentHealth / MathF.Max(1f, _boss.MaxHealth), 0f, 1f);
        _shownRatio = ratio >= _shownRatio ? ratio : MathF.Max(ratio, _shownRatio - (dt * 0.35f));

        RectangleF panel = this.Panel(viewportWidth);
        float opacity = _motion.Opacity;
        RectangleF well = Well(in panel);
        if (_rig is not null && opacity >= 0.5f)
        {
            InterfaceArt.Portrait(batch, _rig, well.Center, 58f, art, animTime);
        }

        ColorRgba color = _motion.Color.WithAlphaFactor(opacity);
        batch.DrawRectangle(new RectangleF(well.X - 1f, well.Y - 1f, well.Width + 2f, well.Height + 2f), color, 2f);

        RectangleF bar = HealthBar(in panel);
        batch.FillRectangle(new RectangleF(bar.X - 1f, bar.Y - 1f, bar.Width + 2f, bar.Height + 2f), UiPalette.BarRim.WithAlphaFactor(opacity));
        batch.FillRectangle(in bar, UiPalette.SlotFill.WithAlphaFactor(opacity));
        float fill = _motion.FillScale;
        if (_shownRatio > ratio + 0.004f)
        {
            batch.FillRectangle(bar with { Width = bar.Width * _shownRatio * fill }, UiPalette.BorderActive.WithAlphaFactor(opacity));
        }

        float width = bar.Width * ratio * fill;
        if (width > 1f)
        {
            batch.FillRectangle(bar with { Width = width }, color);
            batch.FillRectangle(new RectangleF(bar.X, bar.Y, width, 3f), UiPalette.BarHighlight.WithAlphaFactor(opacity));
            batch.FillRectangle(new RectangleF(bar.X, bar.Y + (bar.Height * 0.58f), width, bar.Height * 0.42f), s_shade.WithAlphaFactor(opacity));
        }

        // Phase boundaries (70% and the enrage threshold).
        ColorRgba tick = s_tick.WithAlphaFactor(opacity);
        batch.FillRectangle(Tick(in bar, BossPhase.SecondPhaseFraction), tick);
        batch.FillRectangle(Tick(in bar, BossEnrage.HealthFraction), tick);
    }

    public void DrawText(SpriteBatch spriteBatch, GameFontSet fonts, int viewportWidth)
    {
        if (!_motion.IsVisible)
        {
            return;
        }

        RectangleF panel = this.Panel(viewportWidth);
        float opacity = _motion.Opacity;
        ColorRgba outline = UiPalette.TextOutline.WithAlphaFactor(opacity);
        string name = string.IsNullOrEmpty(_boss.Name) ? GameText.Get("monster.rank.boss") : _boss.Name;

        int cur = (int)MathF.Ceiling(_boss.CurrentHealth);
        int max = (int)MathF.Ceiling(MathF.Max(1f, _boss.MaxHealth));
        Span<char> hpBuffer = stackalloc char[24];
        ReadOnlySpan<char> hp = VitalsClusterWidget.FormatCompactRatio(hpBuffer, cur, max);
        float hpWidth = fonts.Numeric.MeasureString(hp, TextLayoutOptions.Default, 1f).Width;
        float right = panel.Right - RightPadding;
        spriteBatch.DrawOutlinedString(fonts.Numeric, hp, new Vector2(MathF.Floor(right - hpWidth), panel.Y + 9f), UiPalette.TextPrimary.WithAlphaFactor(opacity), outline, 1f);
        UiText.DrawTruncatedOutlinedString(spriteBatch, fonts.Display, name, new Vector2(panel.X + ContentX, panel.Y + 7f), right - hpWidth - panel.X - ContentX - 12f, UiPalette.TextWarm.WithAlphaFactor(opacity), outline, 1f);
    }

    private static RectangleF Well(in RectangleF panel) => new(panel.X + WellInset, panel.Y + WellInset, WellSize, WellSize);

    private static RectangleF HealthBar(in RectangleF panel) => new(panel.X + ContentX, panel.Y + BarY, panel.Width - ContentX - RightPadding, BarH);

    private static RectangleF Tick(in RectangleF bar, float fraction) =>
        new(MathF.Floor(bar.X + (bar.Width * fraction)) - 1f, bar.Y - ((TickHeight - bar.Height) * 0.5f), TickWidth, TickHeight);

    private RectangleF Panel(int viewportWidth) => new(MathF.Floor((viewportWidth - BarW) * 0.5f), this.Top + _motion.OffsetY, BarW, PanelH);
}
