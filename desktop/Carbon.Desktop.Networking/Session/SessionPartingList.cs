// Copyright (c) 2026 PPN Systems. All rights reserved.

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
using Carbon.Desktop.Networking.PlayerTrade;
using Carbon.Desktop.Networking.Replication;
using Carbon.Desktop.Networking.Smelting;
using Carbon.Desktop.Networking.Social;
using Carbon.Desktop.Networking.Storage;
using Carbon.Desktop.Networking.World;
using System.Numerics;
using Carbon.Contracts.Maps.Travel;
using System;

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

        // The mods' assets are the sign-in's and stay when only the hero is left.
        const Partings Left = Partings.SignOut | Partings.HeroLeft;
        const Partings Gone = Partings.LinkLost | Left;
        const Partings Zone = Gone | Partings.Journey;

        _ = core.Partings
            .Free(nameof(GameConfigSession), Partings.SignOut, core.GameData.ModAssets.ClearSessionAssets)
            .Free(nameof(StatusEffectSession), Gone | Partings.Entry, hero.StatusEffects.Clear)
            .Free(nameof(LocomotionSession), Gone, hero.Locomotion.ForgetOxygen)
            .Free(nameof(LocalActionState), Gone | Partings.Entry, ForgetActs)
            .Free(nameof(ForgeSession), Gone | Partings.Entry, hero.ForgeResults.Forget)
            .Free(nameof(LuckyWheelSession), Gone | Partings.Entry, hero.LuckyWheel.Forget)
            .Free(nameof(EnvironmentSession), Gone, scene.Sky.Forget)
            .Free(nameof(ChatSession), Left, services.Chat.Reset)
            .Free(nameof(AchievementSession), Gone | Partings.Entry | Partings.Return, services.Achievements.Reset)
            .Free(nameof(BountySession), Gone, services.Bounties.Reset)
            .Free(nameof(SocialSession), Gone, services.Social.Reset)
            .Free("openMail", Partings.LinkLost, services.Mail.Close) // the unread count is polled again
            .Free(nameof(MailSession), Left, services.Mail.Reset)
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
            .Locked("queuedEvents", Left, core.World.DiscardPending)
            .Locked("generation", Left, () => _ = core.World.AdvanceGeneration())
            .Locked("figures", Gone | Partings.Entry | Partings.Return | Partings.Journey, core.World.Entities.ForgetEverybody)
            .Locked("purse", Partings.Entry, core.Local.Purse.Empty)
            .Locked("walletNumber", Partings.Return, core.Local.Purse.ForgetNumber)
            .Locked("needs", Partings.Entry | Partings.Return, core.Local.Needs.Reset)
            .Locked("zone", Left, scene.Surroundings.ResetLocked)
            .Locked("drawn", Left | Partings.Entry | Partings.Journey, core.Feedback.ForgetDrawnLocked)
            .Locked("notices", Left | Partings.Entry, core.Feedback.ForgetNoticesLocked)
            .Locked("changedChunks", Left | Partings.Arrival | Partings.Answer, core.World.Changed.Clear)
            .Locked("chunkRequests", Partings.Arrival | Partings.Answer, scene.ChunkFetch.Requests.Reset)
            .Locked("bag", Left | Partings.Entry, carried.Filling.ForgetLocked)
            .Locked("prediction", Left, hero.Movement.ResetLocked)
            .Locked("world", Left, core.World.LeaveLocked)
            .Locked("construction", Left, scene.Construction.ClearLocked)
            .Locked("comfort", Left, scene.Comfort.ForgetLocked)
            .Locked("ownFigure", Left, () =>
            {
                core.Avatar.LeaveWorldLocked();
                core.Avatar.VisualOffset = Vector2.Zero;
            })
            .Locked("correction", Left | Partings.Arrival | Partings.Entry | Partings.Return, core.Correction.Discard)
            .Locked("harvest", Left | Partings.Journey, core.Avatar.ForgetHarvest)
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
            .Locked("stamina", Left, () => hero.Locomotion.Stamina.Reset(100f))
            .Locked("hero", Left, core.Local.Reset)
            .Locked("earlierSky", Partings.Arrival, (in to) => scene.Sky.DropOlderThan(to.ServerTick));
    }
}
