// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.ScreenshotTool.Drivers;

/// <summary>
/// Holds what a picture under the ground needs: a dread of its own (<c>CARBON_CAPTURE_DREAD_LEVEL=0..1</c>) and the naming of
/// the land or of a fall at one moment (<c>CARBON_CAPTURE_DEEP_ARRIVAL=seconds</c>, <c>CARBON_CAPTURE_DEATH_AGE=seconds</c>).
/// </summary>
/// <param name="setup">What the drivers are built from.</param>
internal sealed class UnderworldDriver(CaptureSetup setup) : CaptureDriver
{
    public override void Update(int frame)
    {
        setup.Hud.State.DreadPreview = setup.Words.DreadLevel;
        if (setup.Words.DeathAge is float fallen && setup.Hud.State.DeathPreview is not null)
        {
            setup.Hud.Surface.Death.Hold(fallen);
        }

        if (setup.Words.DeepArrivalAge is float age && setup.Hud.Stepper.Underworld.Land is { } land)
        {
            setup.Hud.Elements.DeepArrival.Widget.Hold(land, age);
        }
    }
}
