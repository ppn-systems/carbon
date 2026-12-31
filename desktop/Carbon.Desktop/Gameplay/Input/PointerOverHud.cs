// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Gameplay.Input.WorldPresses;
using Carbon.Desktop.Hud.Composition;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Input;

namespace Carbon.Desktop.Gameplay.Input;

/// <summary>Where the pointer is: on a window, on a plate of the HUD or on the world behind them.</summary>
internal sealed class PointerOverHud(IWorldReadModel world, HudOverlayRenderer hud)
{
    /// <summary>Returns what is under <paramref name="mouse"/>, in window pixels.</summary>
    public PointerPlace PlaceOf(Vector2 mouse, int width, int height)
    {
        // The death screen takes the pointer, with the HUD hidden too.
        if (world.Death.View is not null)
        {
            return PointerPlace.Window;
        }

        HudUiState state = hud.State;
        if (state.IsVisible && state.Windows.HasOpen)
        {
            if (!hud.Input.IsPointInActiveModal(mouse, width, height))
            {
                return PointerPlace.BesideWindow;
            }

            return state.Windows.Current == hud.WorldMapWindow ? PointerPlace.MapWindow : PointerPlace.Window;
        }

        return hud.PlateAt(world, mouse, width, height) switch
        {
            PlateKind.Plate => PointerPlace.Plate,
            PlateKind.Slots => PointerPlace.Slots,
            PlateKind.Radar => PointerPlace.Radar,
            PlateKind.None or _ => PointerPlace.Open,
        };
    }

    /// <summary>Whether it is on a plate of the HUD: what is drawn there takes the press, not the world behind it.</summary>
    public bool IsOver(in WorldPress press) => hud.PlateAt(world, press.Input.MouseScreenPosition, press.Width, press.Height) != PlateKind.None;
}
