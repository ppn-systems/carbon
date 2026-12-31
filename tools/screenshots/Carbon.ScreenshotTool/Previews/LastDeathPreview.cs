// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Entities.Death;
using Carbon.Contracts.Entities.Death.S2C;
using Carbon.Desktop.Networking.Player.Combat;

namespace Carbon.ScreenshotTool.Previews;

/// <summary>
/// <c>death-last</c> and <c>looking-on</c> (ADR-202): the screen of a death that ended a life, and the world as it is seen
/// once the player looks on. Both go through the session's own death, so the picture is drawn as in play.
/// </summary>
/// <param name="seed">What the preview is made from.</param>
/// <param name="looksOn">Whether the player has chosen to look on.</param>
internal sealed class LastDeathPreview(PreviewSeed seed, bool looksOn) : MomentPreview(seed)
{
    private readonly PreviewSeed _seed = seed;

    protected override bool TryStart()
    {
        if (_seed.Session.Death is not DeathSession death)
        {
            return false;
        }

        using PlayerDiedEvent packet = new() { Cause = DeathCause.Monster, EndedOnDay = 12 };
        death.OnPlayerDiedEvent(packet);
        return !looksOn || death.LookOn();
    }
}
