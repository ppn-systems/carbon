// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Common;
using Carbon.Contracts.Items;
using Carbon.Contracts.Items.S2C;
using Carbon.Contracts.Social;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Hud;
using Carbon.Desktop.Networking.Bounties;
using Carbon.Items.Crafting;

namespace Carbon.ScreenshotTool;

/// <summary>
/// <c>CARBON_UI_PREVIEW=toasts-long|bounty-done|pinned-column|chat-limit</c>: the longest things the HUD has to say
/// (prompt 236). Visual only: the server is told nothing.
/// </summary>
internal sealed class HudSayingPreview
{
    public const string LongToasts = "toasts-long";
    public const string BountyDone = "bounty-done";
    public const string PinnedColumn = "pinned-column";
    public const string ChatLimit = "chat-limit";

    // Monster archetype of the boss with the longest name, "Pharaoh Bọ Hung Mặt Trời".
    private const ushort LongestBountyTarget = 138;

    private long _nextMs;
    private bool _done;

    /// <summary>Applies <paramref name="preview"/> when it is one of this class's; returns whether it was.</summary>
    public bool Apply(HudOverlayRenderer hud, IWorldSession session, string preview)
    {
        switch (preview)
        {
            case LongToasts:
                this.PushLongToasts(hud);
                return true;
            case BountyDone:
                PushFinishedBounty(session);
                return true;
            case PinnedColumn:
                this.PinTallestRecipes(hud, session);
                return true;
            case ChatLimit:
                this.TypeNearLimit(hud);
                return true;
            default:
                return false;
        }
    }

    // Pushed again every 4 s, so any capture frame holds them.
    private void PushLongToasts(HudOverlayRenderer hud)
    {
        long nowMs = Environment.TickCount64;
        if (nowMs < _nextMs)
        {
            return;
        }

        _nextMs = nowMs + 4000L;
        hud.PushNotification(GameText.Format("net.server_busy_wait", new TextArg("seconds", 120)), NoticeTone.Warning);
        hud.PushNotification(GameText.Get("forge.need_station"), NoticeTone.Info);
        hud.PushNotification(GameText.Get("pets.result.not_yours"), NoticeTone.Error);
        hud.PushNotification(GameText.Get("defence.notice.bag_locked"), NoticeTone.Warning);
        hud.PushNotification(GameText.Get("duel.invite_sent"), NoticeTone.Success);
    }

    // The board is pushed again each frame: a board of the server's own would otherwise take its place.
    private static void PushFinishedBounty(IWorldSession session)
    {
        if (session.Bounties is not BountySession bounties || bounties.CurrentView.HasActiveContract)
        {
            return;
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
    }

    private void PinTallestRecipes(HudOverlayRenderer hud, IWorldSession session)
    {
        ReadOnlySpan<CraftingRecipe> recipes = session.Items.Rules.Recipes.All;
        // Asked every frame: the HUD loads the character's own pins after the first one.
        if (recipes.Length == 0 || hud.State.Marks.Pins.Count >= CharacterMarks.MaxPins)
        {
            return;
        }

        CraftingRecipe[] tallest = recipes.ToArray();
        Array.Sort(tallest, static (a, b) => b.Ingredients.Count.CompareTo(a.Ingredients.Count));
        for (int i = 0; i < tallest.Length && hud.State.Marks.Pins.Count < CharacterMarks.MaxPins; i++)
        {
            if (!hud.State.Marks.IsPinned(tallest[i].Id))
            {
                _ = hud.State.Marks.TryTogglePin(tallest[i].Id);
            }
        }
    }

    private void TypeNearLimit(HudOverlayRenderer hud)
    {
        if (_done)
        {
            return;
        }

        _done = true;
        hud.State.Chat.Address.Use(ChatChannel.Nearby);
        hud.State.Chat.BeginTyping();
        const string Sentence = "Bán quặng sắt giá rẻ ở chợ Skyhaven, ai mua thì nhắn mình nhé. ";
        for (int i = 0; i < ChatLimits.MaxTextLength - 8; i++)
        {
            _ = hud.State.Chat.InputLine.Insert(Sentence[i % Sentence.Length]);
        }
    }
}
