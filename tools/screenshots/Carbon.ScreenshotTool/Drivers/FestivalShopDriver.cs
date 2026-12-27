// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Entities.Presence;
using Carbon.Progression.Actors;

namespace Carbon.ScreenshotTool.Drivers;

/// <summary>
/// <c>CARBON_CAPTURE_MODAL=festival</c>: the keeper arrives a moment after the world does, so the shop is opened once the
/// keeper is in view.
/// </summary>
/// <param name="setup">What the drivers are built from.</param>
internal sealed class FestivalShopDriver(CaptureSetup setup) : CaptureDriver
{
    private readonly bool _asked = setup.Automation.CaptureModal == "festival";

    public override bool OpensItsOwnWindow => _asked;

    public override void AfterRender(in CaptureFrame view)
    {
        for (int i = 0; _asked && i < view.Remotes.Count && !setup.Hud.FestivalWindow.IsOpen; i++)
        {
            if (view.Remotes[i].Kind == EntityKind.Npc && view.Remotes[i].ArchetypeId == WorldActorCatalog.FestivalKeeper)
            {
                setup.Hud.FestivalWindow.Open(view.Remotes[i].NetworkId);
            }
        }
    }

    public override bool IsCaptureWaiting(in CaptureFrame view) => _asked && !setup.Hud.FestivalWindow.IsOpen;
}
