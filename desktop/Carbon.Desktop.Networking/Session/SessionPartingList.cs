// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Maps.Travel;
using Carbon.Desktop.Networking.Achievements;
using Carbon.Desktop.Networking.Auction;
using Carbon.Desktop.Networking.Bounties;
using Carbon.Desktop.Networking.Chat;
using Carbon.Desktop.Networking.Codex;
using Carbon.Desktop.Networking.Commerce;
using Carbon.Desktop.Networking.Configuration;
using Carbon.Desktop.Networking.Crafting;
using Carbon.Desktop.Networking.Duels;
using Carbon.Desktop.Networking.GuildWars;
using Carbon.Desktop.Networking.Mail;
using Carbon.Desktop.Networking.Parties;
using Carbon.Desktop.Networking.Pets;
using Carbon.Desktop.Networking.Player;
using Carbon.Desktop.Networking.Player.Activities;
using Carbon.Desktop.Networking.Player.Combat;
using Carbon.Desktop.Networking.Player.Movement;
using Carbon.Desktop.Networking.PlayerTrade;
using Carbon.Desktop.Networking.Replication;
using Carbon.Desktop.Networking.Smelting;
using Carbon.Desktop.Networking.Social;
using Carbon.Desktop.Networking.Storage;
using Carbon.Desktop.Networking.World;
using Carbon.Desktop.Networking.World.Lifecycle;

namespace Carbon.Desktop.Networking.Session;

/// <summary>
/// Who forgets when: one line each, the features in their order and then what no feature keeps.
/// <see cref="SessionPartings"/> says how a parting runs them. What a way in or out leaves standing has no line for it.
/// </summary>
internal static class SessionPartingList
{
    public static void List(SessionComposition parts)
    {
        ArgumentNullException.ThrowIfNull(parts);
        SessionCore core = parts.Core;
        SessionCarried carried = parts.Carried;
        SessionServices services = parts.Services;
        SessionHero hero = parts.Hero;
        SessionScene scene = parts.Scene;
        void ForgetActs()
        {
            lock (core.World.Gate)
            {
                carried.Action.Forget();
            }
        }

        const Partings Gone = Partings.LinkLost | Partings.SignOut;
        const Partings Zone = Gone | Partings.Journey;

        _ = core.Partings
            .Free(nameof(GameConfigSession), Partings.SignOut, core.GameData.ModAssets.ClearSessionAssets)
            .Free(nameof(StatusEffectSession), Gone | Partings.Entry, hero.StatusEffects.Clear)
            .Free(nameof(SwimSession), Gone, hero.Swim.ForgetOxygen)
            .Free(nameof(LocalActionState), Gone | Partings.Entry, ForgetActs)
            .Free(nameof(ForgeSession), Gone | Partings.Entry, hero.ForgeResults.Forget)
            .Free(nameof(LuckyWheelSession), Gone | Partings.Entry, hero.LuckyWheel.Forget)
            .Free(nameof(EnvironmentSession), Gone, scene.Sky.Forget)
            .Free(nameof(ChatSession), Partings.SignOut, services.Chat.Reset)
            .Free(nameof(AchievementSession), Gone | Partings.Entry | Partings.Return, services.Achievements.Reset)
            .Free(nameof(BountySession), Gone, services.Bounties.Reset)
            .Free(nameof(SocialSession), Gone, services.Social.Reset)
            .Free("openMail", Partings.LinkLost, services.Mail.Close) // the unread count is polled again
            .Free(nameof(MailSession), Partings.SignOut, services.Mail.Reset)
            .Free(nameof(AuctionSession), Gone, services.Auction.Close)
            .Free(nameof(TraderSession), Gone, services.Trading.Reset)
            .Free(nameof(FurnaceSession), Gone, services.Smelting.Close)
            .Free(nameof(ChestSession), Gone, services.Chest.Reset)
            .Free(nameof(ChestSession), Partings.Arrival, services.Chest.Close)
            .Free(nameof(ChestSession), Partings.Arrival, services.Chest.ForgetWatch)
            .Free(nameof(CodexSession), Gone, services.Codex.Reset)
            .Free(nameof(PlayerTradeSession), Gone, services.PlayerTrade.Reset)
            .Free(nameof(DuelSession), Gone, services.Duels.Reset)
            .Free(nameof(GuildWarSession), Gone, services.GuildWars.Reset)
            .Free(nameof(PartySession), Gone, services.Party.Reset)
            .Free("partyPings", Partings.Journey, services.Party.ClearPings)
            .Free(nameof(PetSession), Gone, services.Pets.Reset)
            .Free(nameof(DeathSession), Zone, services.Death.Reset)
            .Free(nameof(FishingSession), Zone, services.Fishing.Reset)
            .Free(nameof(FarmingSession), Zone, services.Farming.Reset)
            .Free(nameof(QuestSession), Gone, services.Quests.Reset)
            .Free(nameof(TreasureSession), Zone, services.Treasure.Reset)
            .Free(nameof(Bosses.WorldBossSession), Zone, services.WorldBoss.Reset)
            .Free(nameof(SeasonSession), Zone, services.Season.Reset)
            .Free(nameof(TowerSession), Gone, services.Tower.Reset)
            .Free(nameof(TowerSession), Partings.Journey, (in to) => services.Tower.LeaveArenaUnlessTo(to.WorldId))
            .Free(nameof(RiftSession), Gone, services.Rift.Reset)
            .Free(nameof(TravelSession), Gone, services.Travel.Reset)
            .Free(nameof(NightSleepSession), Zone, carried.NightSleep.Reset)
            .Free(nameof(DefenceSession), Zone, services.Defence.Reset)
            .Free(nameof(LightningSession), Zone, services.Lightning.Reset)
            .Locked("queuedEvents", Partings.SignOut, core.World.DiscardPending)
            .Locked("generation", Partings.SignOut, () => _ = core.World.AdvanceGeneration())
            .Locked("figures", Gone | Partings.Entry | Partings.Return | Partings.Journey, core.World.Entities.ForgetEverybody)
            .Locked("purse", Partings.Entry, core.Local.Purse.Empty)
            .Locked("walletNumber", Partings.Return, core.Local.Purse.ForgetNumber)
            .Locked("needs", Partings.Entry | Partings.Return, core.Local.Needs.Reset)
            .Locked("zone", Partings.SignOut, scene.Surroundings.ResetLocked)
            .Locked("drawn", Partings.SignOut | Partings.Entry | Partings.Journey, core.Feedback.ForgetDrawnLocked)
            .Locked("notices", Partings.SignOut | Partings.Entry, core.Feedback.ForgetNoticesLocked)
            .Locked("changedChunks", Partings.SignOut | Partings.Arrival | Partings.Answer, core.World.Changed.Clear)
            .Locked("chunkRequests", Partings.Arrival | Partings.Answer, scene.ChunkFetch.Requests.Reset)
            .Locked("bag", Partings.SignOut | Partings.Entry, carried.Filling.ForgetLocked)
            .Locked("prediction", Partings.SignOut, hero.Movement.ResetLocked)
            .Locked("world", Partings.SignOut, core.World.LeaveLocked)
            .Locked("construction", Partings.SignOut, scene.Construction.ClearLocked)
            .Locked("comfort", Partings.SignOut, scene.Comfort.ForgetLocked)
            .Locked("ownFigure", Partings.SignOut, () =>
            {
                core.Avatar.LeaveWorldLocked();
                core.Avatar.VisualOffset = Vector2.Zero;
            })
            .Locked("correction", Partings.SignOut | Partings.Arrival | Partings.Entry | Partings.Return, core.Correction.Discard)
            .Locked("harvest", Partings.SignOut | Partings.Journey, core.Avatar.ForgetHarvest)
            .Locked("facing", Partings.Entry, () => carried.Action.Facing = new Vector2(0f, 1f))
            .Locked("townFacing", Partings.Arrival, (in to) =>
            {
                // ADR-187 D8: whoever comes up to the town looks at it, north of the dock.
                if (string.Equals(to.WorldId, WorldPortalTargets.Skyhaven, StringComparison.OrdinalIgnoreCase))
                {
                    carried.Action.Facing = new Vector2(0f, -1f);
                }
            })
            .Locked("waits", Partings.Entry | Partings.Return, core.Local.Waits.Forget)
            .Locked("stamina", Partings.SignOut, () => hero.Stamina.Meter.Reset(100f))
            .Locked("hero", Partings.SignOut, core.Local.Reset)
            .Locked("earlierSky", Partings.Arrival, (in to) => scene.Sky.DropOlderThan(to.ServerTick));
    }
}
