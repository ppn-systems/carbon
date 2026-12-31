// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Contracts.Adventures.Bounties;
using Carbon.Contracts.Adventures.Bounties.S2C;
using Carbon.Contracts.Common;
using Carbon.Desktop.Networking.Activities;

namespace Carbon.ScreenshotTool.Previews;

/// <summary>
/// <c>bounty-done</c>: a finished bounty for the boss with the longest name. The board is pushed again each frame: one of the
/// server's own would otherwise take its place.
/// </summary>
/// <param name="seed">What the preview is made from.</param>
internal sealed class BountyDonePreview(PreviewSeed seed) : UiPreview
{
    // Monster archetype of the boss with the longest name, "Pharaoh Bọ Hung Mặt Trời".
    private const ushort LongestBountyTarget = 138;

    public override Vector2? Apply(in PreviewFrame frame)
    {
        if (seed.Session.Bounties is not BountySession bounties || bounties.Board.HasActiveContract)
        {
            return null;
        }

        using BountyBoardReply status = new()
        {
            Status = OpStatus.Ok,
            Contracts =
            [
                new BountyContractWire
                {
                    SlotIndex = 0, ObjectiveKind = BountyObjectiveKind.KillBossOrElite, State = BountySlotState.Completed,
                    TargetId = LongestBountyTarget, RequiredCount = 1, CurrentCount = 1,
                },
                new BountyContractWire
                {
                    SlotIndex = 1, ObjectiveKind = BountyObjectiveKind.KillBossOrElite, State = BountySlotState.Accepted,
                    TargetId = LongestBountyTarget, RequiredCount = 30, CurrentCount = 12,
                },
            ],
            MaxDailyTurns = 3,
        };
        bounties.OnStatus(status);
        return null;
    }
}
