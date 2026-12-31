// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Linq;
using System.Numerics;
using Carbon.Contracts.Adventures.Bounties;
using Carbon.Contracts.Adventures.Bounties.S2C;
using Carbon.Desktop.Abstractions.World.Activities.Runs;
using Carbon.Desktop.Networking.Activities;

namespace Carbon.ScreenshotTool.Previews;

/// <summary>
/// <c>bounty:&lt;state&gt;</c>: the bounty board with the Mythril contract <c>sealed</c>, <c>hunting</c> or <c>locked</c>
/// behind another taken one, or <c>paid</c>: handed in after a moment, so that the frames after the capture show the seal.
/// The board is pushed again each frame: the server's own would otherwise take its place.
/// </summary>
internal sealed class BountyPreview(PreviewSeed seed) : UiPreview
{
    // The frame the capture is taken on is the twentieth, so the moment starts just after it.
    private const int HandInFrame = 21;
    private const byte Slot = 6;
    private const ushort Target = 138;

    private int _frame;

    private static readonly int[] s_golds = [40, 90, 180, 400, 900, 2000, 4000, 9000];

    public override Vector2? Apply(in PreviewFrame frame)
    {
        if (seed.Session.Bounties is not BountySession bounties)
        {
            return null;
        }

        if (!seed.Hud.BountyBoardWindow.IsOpen)
        {
            float tile = seed.Session.ChunkWorld.TileSize;
            seed.Hud.BountyBoardWindow.Show(
                (int)(seed.Session.LocalPlayerInterpolatedPosition.X / tile), (int)(seed.Session.LocalPlayerInterpolatedPosition.Y / tile));
        }

        bool paid = seed.Argument == "paid" && ++_frame >= HandInFrame;
        BountySlotState state = seed.Argument switch
        {
            "hunting" => BountySlotState.Accepted,
            "paid" when !paid => BountySlotState.Completed,
            _ => BountySlotState.Available,
        };
        if (paid && _frame == HandInFrame)
        {
            BountyBoardView before = bounties.Board;
            seed.Hud.BountyBoardWindow.HandIn.Asked(before.Contracts[Slot], in before);
        }

        this.Push(bounties, state);
        seed.Hud.BountyBoardWindow.Choice.Pick(Slot);
        return null;
    }

    private void Push(BountySession bounties, BountySlotState state)
    {
        byte[] states = new byte[BountyTierCatalog.TierCount];
        ushort[] targets = new ushort[states.Length];
        ushort[] required = new ushort[states.Length];
        ushort[] current = new ushort[states.Length];
        states[Slot] = (byte)state;
        if (state != BountySlotState.Available)
        {
            targets[Slot] = Target;
            required[Slot] = 8;
            current[Slot] = (ushort)(state == BountySlotState.Completed ? 8 : 3);
        }

        if (seed.Argument == "locked")
        {
            states[2] = (byte)BountySlotState.Accepted;
        }

        using BountyBoardReply status = new()
        {
            DayNumber = 12,
            Contracts =
            [
                .. s_golds.Select((gold, i) => new BountyContractWire
                {
                    SlotIndex = (byte)i,
                    ObjectiveKind = (BountyObjectiveKind)1,
                    State = (BountySlotState)states[i],
                    TargetId = targets[i],
                    RequiredCount = required[i],
                    CurrentCount = current[i],
                    RewardGold = gold,
                }),
            ],
            DailyTurnsUsed = 3,
            MaxDailyTurns = 10,
        };
        bounties.OnStatus(status);
    }
}
