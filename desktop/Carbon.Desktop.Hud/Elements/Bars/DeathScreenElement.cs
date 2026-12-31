// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Hud.Banners;
using Carbon.Desktop.Hud.Common;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;

namespace Carbon.Desktop.Hud.Elements.Bars;

/// <summary>The death screen panel: title, killer, gold lost and the Respawn button (ADR-031).</summary>
public sealed class DeathScreenElement : HudElementView
{
    private readonly HudSurface _surface;
    private readonly IWorldCombatView _combat;
    private readonly IWorldEconomyView _economy;

    internal DeathScreenElement(HudSurface surface, IWorldCombatView combat, IWorldEconomyView economy)
    {
        _surface = surface;
        _combat = combat;
        _economy = economy;
    }

    private readonly DeathScreenWidget _widget = new();
    private readonly LastLifeWidget _last = new();

    /// <summary>Gets whether the window is on screen, and so takes a press of the pointer.</summary>
    public bool TakesPointer => _surface.Death.IsWindowShown;

    /// <summary>Gets whether the window stands, and so takes the confirm key.</summary>
    public bool TakesConfirm => _surface.Death.IsWindowStanding;

    internal override void Step(in HudStep step)
    {
        _surface.Death.ReduceMotion = _surface.Settings.Display.ReduceMotion;
        _surface.Death.Step(step.FrameDt, HeroDown.Of(_surface.State.DeathPreview, _combat.Death, _economy.Rift).IsDown);
    }

    internal override void DrawGeometry(in HudFrame f)
    {
        if (f.Death is { IsFinal: true })
        {
            LastLifeWidget.DrawGeometry(f.Geometry, f.ViewportWidth, f.ViewportHeight, _surface.Death.VeilOpacity);
        }
    }

    internal override void DrawSkin(SpriteBatch spriteBatch, in HudFrame f)
    {
        DeathMotion motion = _surface.Death;
        if (!motion.IsWindowShown)
        {
            return;
        }

        if (f.Death is { IsFinal: true })
        {
            LastLifeWidget.DrawSkin(spriteBatch, f.Skin, f.ViewportWidth, f.ViewportHeight, f.BackgroundMouse, motion.WindowOpacity, motion.WindowOffsetY);
        }
        else if (f.Death is DeathView death)
        {
            _widget.DrawSkin(spriteBatch, f.Skin, in death, f.RespawnPending, _economy.LocalPlayerDiamonds, f.ViewportWidth, f.ViewportHeight, f.BackgroundMouse,
                motion.WindowOpacity, motion.WindowOffsetY);
        }
        else
        {
            DeathScreenWidget.DrawWaitSkin(spriteBatch, f.Skin, f.ViewportWidth, f.ViewportHeight, motion.WindowOpacity, motion.WindowOffsetY);
        }
    }

    internal override void DrawText(SpriteBatch spriteBatch, in HudFrame f)
    {
        DeathMotion motion = _surface.Death;
        // The title of a life's end comes with the veil, ahead of the window.
        if (f.Death is { IsFinal: true } ended)
        {
            string realm = GameText.PowerRealmName(_combat.Progression.Current?.PowerRealms.Resolve(_combat.LocalPlayerPower).Code ?? "forsaken_stray");
            _last.DrawText(
                spriteBatch, f.Fonts.Ui, f.Fonts.Display, in ended, realm, f.ViewportWidth, f.ViewportHeight, motion.VeilOpacity,
                motion.WindowOpacity, motion.WindowOffsetY);
            return;
        }

        if (!motion.IsWindowShown)
        {
            return;
        }

        if (f.Death is DeathView death)
        {
            _widget.DrawText(spriteBatch, f.Fonts.Ui, in death, f.RespawnPending, _economy.LocalPlayerDiamonds, f.ViewportWidth, f.ViewportHeight,
                motion.WindowOpacity, motion.WindowOffsetY);
        }
        else
        {
            _widget.DrawWaitText(spriteBatch, f.Fonts.Ui, f.RespawnWait, f.ViewportWidth, f.ViewportHeight, motion.WindowOpacity, motion.WindowOffsetY);
        }
    }

    /// <summary>Returns the Return to Spawn button rectangle (ADR-031), in window pixels.</summary>
    public RectangleF GetRespawnButtonRect(int viewportWidth, int viewportHeight) =>
        this.MapCanvasRectToWindow(DeathWindowLayout.Respawn, viewportWidth, viewportHeight);

    /// <summary>Returns the revive-on-the-spot button rectangle, in window pixels.</summary>
    public RectangleF GetReviveInPlaceButtonRect(int viewportWidth, int viewportHeight) =>
        this.MapCanvasRectToWindow(DeathWindowLayout.ReviveHere, viewportWidth, viewportHeight);

    internal static void CollectFocus(HudFocusTargets targets, IWorldEconomyView economy, IDeathSession deathFeature, int width, int height)
    {
        targets.Add(DeathWindowLayout.Respawn(width, height));
        if (deathFeature.View is DeathView death && (death.IsFinal || death.AffordsRevival(economy.LocalPlayerDiamonds)))
        {
            targets.Add(DeathWindowLayout.ReviveHere(width, height));
        }
    }

    private RectangleF MapCanvasRectToWindow(Func<int, int, RectangleF> rectProvider, int viewportWidth, int viewportHeight)
    {
        (_, viewportWidth, viewportHeight) = _surface.ToCanvas(Vector2.Zero, viewportWidth, viewportHeight);
        RectangleF canvas = rectProvider(viewportWidth, viewportHeight);
        float scale = _surface.Resources.UiScale.Scale;
        return new RectangleF(canvas.X * scale, canvas.Y * scale, canvas.Width * scale, canvas.Height * scale);
    }
}
