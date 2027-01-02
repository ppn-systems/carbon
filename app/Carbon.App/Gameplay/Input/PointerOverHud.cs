// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.App.Abstractions.World.Ports;
using Carbon.App.Hud.Composition;
using Carbon.App.Hud.Elements;
using Carbon.App.Gameplay.Input.WorldPresses;
using Carbon.App.Input;

namespace Carbon.App.Gameplay.Input;

/// <summary>Where the pointer is: on a window, on a plate of the HUD or on the world behind them.</summary>
internal sealed class PointerOverHud(IWorldCombatView combat, HudOverlay hud)
{
    /// <summary>Returns what is under <paramref name="mouse"/>, in window pixels.</summary>
    public PointerPlace PlaceOf(Vector2 mouse, int width, int height)
    {
        // The death screen takes the pointer, with the HUD hidden too.
        if (combat.Death.View is not null)
        {
            return PointerPlace.Window;
        }

        HudState state = hud.State;
        // The reveal takes the buttons wherever the pointer is.
        if (state.IsVisible && hud.Reveal.TakesPresses)
        {
            return PointerPlace.Window;
        }

        if (state.IsVisible && state.Windows.HasOpen)
        {
            if (!hud.Input.IsPointInActiveModal(mouse, width, height))
            {
                return PointerPlace.BesideWindow;
            }

            return state.Windows.Current == hud.WorldMapWindow ? PointerPlace.MapWindow : PointerPlace.Window;
        }

        return hud.PlateAt(mouse, width, height) switch
        {
            PlateKind.Plate => PointerPlace.Plate,
            PlateKind.Slots => PointerPlace.Slots,
            PlateKind.Radar => PointerPlace.Radar,
            PlateKind.None or _ => PointerPlace.Open,
        };
    }

    /// <summary>Whether it is on a plate of the HUD: what is drawn there takes the press, not the world behind it.</summary>
    public bool IsOver(in WorldPress press) => hud.PlateAt(press.Input.MouseScreenPosition, press.Width, press.Height) != PlateKind.None;
}
