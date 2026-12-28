// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Hud;
using System;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Contracts.Common;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Menu;
using Carbon.Desktop.Scenes.Frame;
using Carbon.Desktop.Scenes.Heroes;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Camera;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.Scenes.Director;

namespace Carbon.Desktop.Scenes.InWorld;

/// <summary>Leaving the world: the logout that is waited for, what the screen says meanwhile, and the way to the title.</summary>
internal sealed class WorldExit(MenuFlow flow)
{
    private Task? _pending;
    private Task<OpStatus>? _changing;
    private Action<string>? _refused;
    private float _seconds;

    /// <summary>Gets whether the world is being left: nothing else happens in it then.</summary>
    public bool IsLeaving => _pending is not null;

    /// <summary>Gets whether the screen says the local world is being saved: leaving it has taken over a second.</summary>
    public bool IsShowingSavingNotice => _pending is not null && flow.Target.IsOwnWorld && _seconds > 1f;

    /// <summary>Waits for <paramref name="logout"/> before the title screen.</summary>
    public void Begin(Task logout)
    {
        _changing = null;
        _pending = logout;
        _seconds = 0f;
    }

    /// <summary>
    /// Waits for the world to let the hero go (ADR-204 D3): the choosing of another follows, or
    /// <paramref name="refused"/> is told why not and the game goes on.
    /// </summary>
    public void BeginChangingHero(Task<OpStatus> leaving, Action<string> refused)
    {
        ArgumentNullException.ThrowIfNull(leaving);
        _refused = refused;
        _changing = leaving;
        _pending = leaving;
        _seconds = 0f;
    }

    /// <summary>Counts the wait, and goes to the title screen once the logout has ended, however it ended.</summary>
    public void Advance(SceneContext context, float dt)
    {
        _seconds += dt;
        if (_pending is null || !_pending.IsCompleted)
        {
            return;
        }

        Task completed = _pending;
        _pending = null;
        try
        {
            completed.GetAwaiter().GetResult();
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // Proceed cleanly back to the start screen.
        }

        if (_changing is { } changing)
        {
            _changing = null;
            if (RefusalOf(changing) is { } why)
            {
                _refused?.Invoke(GameText.Get(why));
                return;
            }

            MenuSwitch.To(context, () => new HeroChoiceScene(flow));
            return;
        }

        StartScene? next = null;
        try
        {
            next = new StartScene(flow);
            context.Scenes.ChangeScene(next, transitionDuration: 0.16f);
            next = null;
        }
        finally
        {
            next?.Dispose();
        }
    }

    // The reason the hero stays, as a localization key; null when it left.
    private static string? RefusalOf(Task<OpStatus> leaving) => (leaving.IsCompletedSuccessfully ? leaving.Result : OpStatus.NotFound) switch
    {
        OpStatus.Ok => null,
        OpStatus.Conflict => "settings.change_hero_fight",
        OpStatus.OutOfRange => "settings.change_hero_rift",
        OpStatus.Forbidden => "settings.change_hero_others",
        OpStatus.NotFound or OpStatus.Invalid or OpStatus.RateLimited or OpStatus.InventoryFull or
        OpStatus.EnhancementFailed or _ => "settings.lan_no_answer",
    };

    /// <summary>Draws the saving picture, if it is time for it.</summary>
    public void Draw(SceneContext context, SpriteBatch spriteBatch, HudOverlayRenderer hud)
    {
        context.Device.SetClearColor(new Vector4(0.04f, 0.06f, 0.11f, 1f));
        context.Device.Clear(Silk.NET.OpenGL.ClearBufferMask.ColorBufferBit | Silk.NET.OpenGL.ClearBufferMask.DepthBufferBit);
        hud.UiScale.Resize(context.WindowWidth, context.WindowHeight);
        float scale = hud.UiScale.Scale;
        BitmapFont font = hud.Fonts.Ui;
        spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: ScreenProjection.TopLeft(context.WindowWidth / scale, context.WindowHeight / scale));
        RectangleF screen = new(0f, 0f, context.WindowWidth / scale, context.WindowHeight / scale);
        UiText.DrawCenteredText(spriteBatch, font, GameText.Get("login.saving_world"), in screen, UiPalette.TextWarm, UiPalette.TextOutline, 1.15f);
        spriteBatch.End();
    }
}
