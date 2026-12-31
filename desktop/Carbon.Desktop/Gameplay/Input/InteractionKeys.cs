// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Diagnostics;
using System.Numerics;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Gameplay.Interaction;
using Carbon.Desktop.Input;

namespace Carbon.Desktop.Gameplay.Input;

/// <summary>The keys that use what is near: interact (also held), harvest and door.</summary>
internal sealed class InteractionKeys(IWorldCombatView view, IHeroRequests hero, InteractionController interaction, IWindowOpener windows)
{
    public void Handle(in DesktopInputFrame input, Vector2 cursor)
    {
        interaction.Aim(cursor);
        interaction.UpdateHold(input.InteractHeld, Stopwatch.GetElapsedTime(0).TotalSeconds);
        // In bed with a night to sleep, the key asks for that and nothing near is used (ADR-200 D5).
        if (input.InteractOrPickupPressed && !view.Pose.Sleep.TrySleep())
        {
            _ = interaction.TryInteract(windows);
        }

        if (input.HarvestPressed)
        {
            _ = hero.TryHarvestNearbyProp();
        }

        if (input.ToggleDoorPressed)
        {
            _ = interaction.TryToggleNearestDoor();
        }
    }
}
