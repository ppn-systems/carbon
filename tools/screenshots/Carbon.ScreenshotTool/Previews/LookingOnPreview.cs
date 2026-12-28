// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Entities.Death.S2C;
using Carbon.Desktop.Networking.Player;

namespace Carbon.ScreenshotTool.Previews;

/// <summary><c>looking-on</c> (ADR-202 D11): the world as it is seen once a life has ended and the player looks on.</summary>
/// <param name="seed">What the preview is made from.</param>
internal sealed class LookingOnPreview(PreviewSeed seed) : MomentPreview(seed)
{
    private readonly PreviewSeed _seed = seed;

    protected override bool TryStart()
    {
        if (_seed.Session.Death is not DeathSession death)
        {
            return false;
        }

        using PlayerDiedEvent packet = new() { EndedOnDay = 12 };
        death.OnPlayerDiedEvent(packet);
        return death.LookOn();
    }
}
