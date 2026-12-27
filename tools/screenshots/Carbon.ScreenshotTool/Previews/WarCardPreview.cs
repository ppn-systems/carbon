// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Social.GuildWars;
using Carbon.Contracts.Social.GuildWars.S2C;
using Carbon.Desktop.Networking.GuildWars;

namespace Carbon.ScreenshotTool.Previews;

/// <summary><c>war-card</c>: a war in its fight, so the war card shows above whatever else is at the top.</summary>
/// <param name="seed">What the preview is made from.</param>
internal sealed class WarCardPreview(PreviewSeed seed) : OncePreview
{
    protected override bool TryShow()
    {
        if (seed.Session.GuildWars is not GuildWarSession wars)
        {
            return false;
        }

        using GuildWarChangedEvent status = new()
        {
            Phase = GuildWarPhase.Fighting,
            OpponentName = "Hắc Long",
            OpponentTag = "HL",
            OwnScore = 120,
            EnemyScore = 95,
            TimeLeftMs = 600_000U,
        };
        wars.OnStatus(status);
        return true;
    }
}
