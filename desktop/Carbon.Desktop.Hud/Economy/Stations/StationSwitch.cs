// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Configuration.Input;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Localization.Text;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.Ui.Skin.Elements;
using Carbon.Economy.Vendor;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Economy.Stations;

/// <summary>
/// The buttons that lead from one window of a station to another, the shown one pressed in: drawn and hit-tested here for
/// the crafting, forge and repair windows alike. It draws nothing where the place serves one window.
/// </summary>
internal sealed class StationSwitch
{
    private const float TipPadding = 6f;

    private readonly CachedText[] _tips = CachedText.CreateArray(3);

    /// <summary>Raised with the shown window, the asked one and the session when another window is pressed.</summary>
    public event Action<StationScreen, StationScreen, IWorldSession>? Chosen;

    /// <summary>Takes a press; returns whether it was on the switch.</summary>
    public bool TryPress(Vector2 mouse, in RectangleF window, StationScreen shown, IWorldSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        StationOffer offer = StationScreens.Read(session, shown);
        if (!TryHit(mouse, in window, in offer, out StationScreen screen))
        {
            return false;
        }

        if (screen != shown)
        {
            this.Chosen?.Invoke(shown, screen, session);
        }

        return true;
    }

    /// <summary>Gives the buttons to the keyboard and gamepad focus.</summary>
    public static void CollectFocus(HudFocusTargets targets, in RectangleF window, in StationOffer offer)
    {
        ArgumentNullException.ThrowIfNull(targets);
        for (int i = 0; offer.IsSwitch && i < offer.Count; i++)
        {
            targets.Add(StationSwitchLayout.Button(in window, i, offer.Count));
        }
    }

    public static void DrawSkin(
        SpriteBatch spriteBatch, NineSliceUiSkin skin, in RectangleF window, in StationOffer offer, StationScreen shown, Vector2? mouse, bool pointerDown)
    {
        for (int i = 0, at = 0; offer.IsSwitch && i < 3; i++)
        {
            StationScreen screen = (StationScreen)i;
            if (!offer.Serves(screen))
            {
                continue;
            }

            RectangleF button = StationSwitchLayout.Button(in window, at++, offer.Count);
            if (screen == shown)
            {
                skin.DrawInset(spriteBatch, in button, UiPalette.SlotSelectedFill, UiPalette.BorderActive);
            }
            else
            {
                UiButton.Draw(spriteBatch, skin, in button, UiButtonKind.Secondary, UiButton.Resolve(in button, mouse, pointerDown));
            }
        }
    }

    public static void DrawGlyphs(GeometryBatch batch, in RectangleF window, in StationOffer offer, StationScreen shown)
    {
        for (int i = 0, at = 0; offer.IsSwitch && i < 3; i++)
        {
            StationScreen screen = (StationScreen)i;
            if (!offer.Serves(screen))
            {
                continue;
            }

            RectangleF button = StationSwitchLayout.Button(in window, at++, offer.Count);
            StationGlyphs.Draw(batch, screen, in button, screen == shown ? UiPalette.TextWarm : UiPalette.TextPrimary, UiPalette.EmberLight);
        }
    }

    /// <summary>Draws the name and key of the button under the pointer, in passes of its own, over the window.</summary>
    public void DrawTip(in HudWindowFrame frame, in RectangleF window, in StationOffer offer)
    {
        if (frame.Mouse is not { } mouse || !TryHit(mouse, in window, in offer, out StationScreen screen))
        {
            return;
        }

        string text = _tips[(int)screen].Format("station.switch.tip", new TextArg("name", GameText.Get(NameKey(screen))), new TextArg("key", GameText.KeyName(ActionOf(screen))));
        BitmapFont font = frame.Font;
        float width = font.MeasureString(text, TextLayoutOptions.Default, UiMetrics.CaptionScale).Width + (TipPadding * 2f);
        RectangleF button = ButtonOf(in window, in offer, screen);
        RectangleF box = new(MathF.Floor(button.X + (button.Width * 0.5f) - (width * 0.5f)), button.Bottom + 6f, width, 22f);
        frame.SpriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: frame.ScreenProj);
        frame.Skin.DrawInset(frame.SpriteBatch, in box, UiPalette.WindowFill, UiPalette.BorderOuter);
        UiText.DrawCenteredText(frame.SpriteBatch, font, text, in box, UiPalette.TextPrimary, UiPalette.TextOutline, UiMetrics.CaptionScale);
        frame.SpriteBatch.End();
    }

    internal static string NameKey(StationScreen screen) => screen switch
    {
        StationScreen.Craft => "station.switch.craft",
        StationScreen.Enhance => "station.switch.enhance",
        StationScreen.Repair or _ => "station.switch.repair",
    };

    internal static GameAction ActionOf(StationScreen screen) => screen switch
    {
        StationScreen.Craft => GameAction.Craft,
        StationScreen.Enhance => GameAction.Forge,
        StationScreen.Repair or _ => GameAction.Repair,
    };

    private static RectangleF ButtonOf(in RectangleF window, in StationOffer offer, StationScreen screen)
    {
        int at = 0;
        for (StationScreen before = StationScreen.Craft; before < screen; before++)
        {
            at += offer.Serves(before) ? 1 : 0;
        }

        return StationSwitchLayout.Button(in window, at, offer.Count);
    }

    private static bool TryHit(Vector2 mouse, in RectangleF window, in StationOffer offer, out StationScreen screen)
    {
        for (int i = 0; offer.IsSwitch && i < 3; i++)
        {
            screen = (StationScreen)i;
            if (offer.Serves(screen) && ButtonOf(in window, in offer, screen).Contains(mouse))
            {
                return true;
            }
        }

        screen = StationScreen.Craft;
        return false;
    }
}
