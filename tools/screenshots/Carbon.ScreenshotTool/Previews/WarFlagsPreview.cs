// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Social.GuildWars;
using Carbon.Contracts.Social.GuildWars.S2C;
using Carbon.Desktop.Networking.GuildWars;

namespace Carbon.ScreenshotTool.Previews;

/// <summary><c>war-flags</c>: a war on the first arena with one flag of each holder.</summary>
/// <param name="seed">What the preview is made from.</param>
internal sealed class WarFlagsPreview(PreviewSeed seed) : OncePreview
{
    protected override bool TryShow()
    {
        if (!seed.Session.IsReady || seed.Session.GuildWars is not GuildWarSession wars)
        {
            return false;
        }

        using GuildWarChangedEvent status = new()
        {
            Phase = GuildWarPhase.Fighting,
            SignedUp = true,
            OpponentName = "Hắc Long",
            OpponentTag = "HL",
            OwnScore = 120,
            EnemyScore = 95,
            CentreFlag = GuildWarFlagOwner.Own,
            NorthFlag = GuildWarFlagOwner.Enemy,
            SouthFlag = GuildWarFlagOwner.Neutral,
            TimeLeftMs = 600_000U,
        };
        wars.OnStatus(status);
        return true;
    }
}
