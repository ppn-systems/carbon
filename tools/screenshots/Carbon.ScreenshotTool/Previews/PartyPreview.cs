// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Social.Parties;
using Carbon.Contracts.Social.Parties.S2C;
using Carbon.Desktop.Networking.Parties;

namespace Carbon.ScreenshotTool.Previews;

/// <summary>
/// <c>party-confirm|party-away</c>: a party of three. <c>party-away</c> has one member gone, so the frame says so in words.
/// </summary>
/// <param name="seed">What the preview is made from.</param>
/// <param name="away">Whether one member lost the connection.</param>
internal sealed class PartyPreview(PreviewSeed seed, bool away) : OncePreview
{
    protected override bool TryShow()
    {
        if (seed.Session.Parties is not PartySession parties)
        {
            return false;
        }

        using PartyChangedEvent status = new()
        {
            Members =
            [
                new PartyMemberWire { Name = seed.Session.ActiveCharacterName, IsOnline = true },
                new PartyMemberWire { Name = "Bao", IsOnline = !away },
                new PartyMemberWire { Name = "Cid", IsOnline = true },
            ],
            LeaderIndex = 0,
            SelfIndex = 0,
        };
        parties.OnStatus(status);
        return true;
    }
}
