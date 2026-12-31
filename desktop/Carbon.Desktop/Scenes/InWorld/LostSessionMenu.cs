// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Connection;
using Carbon.Desktop.Hud.Composition;
using Carbon.Desktop.Hud.Settings;

namespace Carbon.Desktop.Scenes.InWorld;

/// <summary>Opens the menu once when the session cannot recover, so that Back to Title Screen is offered.</summary>
internal sealed class LostSessionMenu(HudOverlayRenderer hud)
{
    private bool _opened;

    /// <summary>Looks at the link; once a frame, after the HUD's step.</summary>
    public void Check()
    {
        // A refused sign-in, a hero entered elsewhere, or a local world that let this player go.
        if (hud.Elements.Connection.State is SessionLinkState.SignedOut or SessionLinkState.PlayedElsewhere
                or SessionLinkState.HostClosedWorld or SessionLinkState.SentOutByHost
            && !_opened)
        {
            _opened = true;
            hud.OpenSettings(SettingsPage.Menu);
        }
    }
}
