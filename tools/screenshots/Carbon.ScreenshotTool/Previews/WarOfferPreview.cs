// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Social.GuildWars;
using Carbon.Contracts.Social.GuildWars.S2C;
using Carbon.Contracts.Social.Notices;
using Carbon.Desktop.Networking.GuildWars;

namespace Carbon.ScreenshotTool.Previews;

/// <summary><c>war-offer</c>: another guild's challenge waits.</summary>
/// <param name="seed">What the preview is made from.</param>
internal sealed class WarOfferPreview(PreviewSeed seed) : OncePreview
{
    protected override bool TryShow()
    {
        if (seed.Session.GuildWars is not GuildWarSession wars)
        {
            return false;
        }

        using GuildWarChangedEvent status = new()
        {
            Phase = GuildWarPhase.Challenged,
            OpponentName = "Hắc Long",
            OpponentTag = "HL",
            Incoming = true,
            TimeLeftMs = 240_000U,
        };
        wars.OnStatus(status);
        seed.Hud.State.Chat.Add(SampleChat.Offer(SystemNoticeKind.GuildWarChallenge, 5U, "Hắc Long", "HL"));
        return true;
    }
}
