// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Entities.Pets;
using Carbon.Desktop.Abstractions.Session;

namespace Carbon.ScreenshotTool.Drivers;

/// <summary>
/// Feeds the pet that is out before a capture (<c>CARBON_CAPTURE_PET_FEED=1</c>) with what lies in the first hotbar slot.
/// An ordinary request, which the server refuses while the pet is full, so it is asked again until the pet has eaten.
/// </summary>
/// <param name="session">The world session.</param>
/// <param name="asked">Whether the scenario asks for a meal.</param>
internal sealed class PetMealDriver(IWorldSession session, bool asked) : CaptureDriver
{
    private const int FirstFrame = 120;

    /// <summary>Frames between two tries.</summary>
    private const int Step = 120;
    private const int LastFrame = 3000;

    private bool _eaten;

    /// <summary>Gets what was asked for and did not happen, or <see langword="null"/>.</summary>
    public override string? Failure => asked && !_eaten ? "the pet was not fed" : null;

    public override void Update(int frame)
    {
        if (!asked || _eaten)
        {
            return;
        }

        if (session.Pets.View.Result == PetResult.Fed)
        {
            _eaten = true;
            Console.WriteLine($"[Subject] pet fed at frame {frame}");
        }
        else if (frame >= FirstFrame && frame % Step == 0 && session.Pets.View.ActiveSlot >= 0)
        {
            session.Bag.SelectHotbarSlot(0);
            _ = session.Pets.TrySend(PetAction.Feed, (byte)session.Pets.View.ActiveSlot, session.SelectedHotbarSlot);
        }
    }

    public override bool IsCaptureWaiting(in CaptureFrame view) => asked && !_eaten && view.Frame < LastFrame;
}
