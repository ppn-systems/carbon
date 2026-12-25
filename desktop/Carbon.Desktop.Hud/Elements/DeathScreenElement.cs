// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Session;
using System.Numerics;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Hud.Banners;
using Carbon.Graphics.Batching.Sprites;

using System;
using Carbon.Graphics.Batching.Common;
using Carbon.Desktop.Hud.Windows;
namespace Carbon.Desktop.Hud.Elements;

/// <summary>The death screen panel: title, killer, gold lost and the Respawn button (ADR-031).</summary>
public sealed class DeathScreenElement : HudElementView
{
    private readonly HudSurface _surface;

    internal DeathScreenElement(HudSurface surface) => _surface = surface;

    private readonly DeathScreenWidget _widget = new();

    /// <summary>Gets whether the window is on screen, and so takes a press of the pointer.</summary>
    public bool TakesPointer => _surface.Death.IsWindowShown;

    /// <summary>Gets whether the window stands, and so takes the confirm key.</summary>
    public bool TakesConfirm => _surface.Death.IsWindowStanding;

    internal override HudElement Element => HudElement.DeathScreen;

    internal override void Step(in HudStep step)
    {
        _surface.Death.ReduceMotion = _surface.Settings.ReduceMotion;
        bool down = (_surface.State.DeathPreview ?? step.World.LocalDeath) is not null
            || (step.World.Rift.IsRunning && step.World.Rift.RespawnSeconds > 0);
        _surface.Death.Step(step.FrameDt, down);
    }

    internal override void DrawSkin(SpriteBatch spriteBatch, in HudFrame f)
    {
        DeathMotion motion = _surface.Death;
        if (!motion.IsWindowShown)
        {
            return;
        }

        if (f.Death is DeathView death)
        {
            _widget.DrawSkin(spriteBatch, f.Skin, in death, f.RespawnPending, f.World.LocalPlayerDiamonds, f.ViewportWidth, f.ViewportHeight, f.BackgroundMouse,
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
        if (!motion.IsWindowShown)
        {
            return;
        }

        if (f.Death is DeathView death)
        {
            _widget.DrawText(spriteBatch, f.Fonts.Ui, in death, f.RespawnPending, f.World.LocalPlayerDiamonds, f.ViewportWidth, f.ViewportHeight,
                motion.WindowOpacity, motion.WindowOffsetY);
        }
        else
        {
            _widget.DrawWaitText(spriteBatch, f.Fonts.Ui, f.RespawnWait, f.ViewportWidth, f.ViewportHeight, motion.WindowOpacity, motion.WindowOffsetY);
        }
    }

    /// <summary>Returns the Return to Spawn button rectangle (ADR-031), in window pixels.</summary>
    public RectangleF GetRespawnButtonRect(int viewportWidth, int viewportHeight) =>
        this.MapCanvasRectToWindow(DeathScreenWidget.GetRespawnButtonRect, viewportWidth, viewportHeight);

    /// <summary>Returns the revive-on-the-spot button rectangle, in window pixels.</summary>
    public RectangleF GetReviveInPlaceButtonRect(int viewportWidth, int viewportHeight) =>
        this.MapCanvasRectToWindow(DeathScreenWidget.GetReviveInPlaceButtonRect, viewportWidth, viewportHeight);

    internal static void CollectFocus(HudFocusTargets targets, IWorldSession world, int width, int height)
    {
        targets.Add(DeathScreenWidget.GetRespawnButtonRect(width, height));
        if (world.LocalDeath is DeathView death && death.AffordsRevival(world.LocalPlayerDiamonds))
        {
            targets.Add(DeathScreenWidget.GetReviveInPlaceButtonRect(width, height));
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
