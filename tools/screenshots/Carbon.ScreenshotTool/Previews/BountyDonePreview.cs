// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Contracts.Adventures.Bounties;
using Carbon.Contracts.Adventures.Bounties.S2C;
using Carbon.Contracts.Common;
using Carbon.Desktop.Networking.Bounties;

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

        using BountyStatusSync status = new()
        {
            Status = OpStatus.Ok,
            SlotIndices = [0, 1],
            ObjectiveKinds = [(byte)BountyObjectiveKind.KillBossOrElite, (byte)BountyObjectiveKind.KillBossOrElite],
            SlotStates = [(byte)BountySlotState.Completed, (byte)BountySlotState.Accepted],
            TargetIds = [LongestBountyTarget, LongestBountyTarget],
            RequiredCounts = [1, 30],
            CurrentCounts = [1, 12],
            MaxDailyTurns = 3,
        };
        bounties.OnStatus(status);
        return null;
    }
}
