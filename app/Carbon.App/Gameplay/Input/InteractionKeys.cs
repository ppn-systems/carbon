// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Diagnostics;
using System.Numerics;
using Carbon.App.Abstractions.World.Ports;
using Carbon.App.Gameplay.Interaction;
using Carbon.App.Input;

namespace Carbon.App.Gameplay.Input;

/// <summary>The keys that use what is near: interact (also held), harvest and door.</summary>
internal sealed class InteractionKeys(IWorldCombatView view, IHeroRequests hero, InteractionController interaction, IWindowOpener windows)
{
    /// <summary>Ends what a held key was repeating.</summary>
    public void LetGo() => interaction.UpdateHold(held: false, now: 0d);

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
