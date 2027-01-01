// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.Achievements;
using Carbon.Application.Achievements.State;
using Carbon.Application.Chat;
using Carbon.Application.Social;
using Carbon.Application.World.Deeds;
using Carbon.Runtime.Composition.Parts;
using Carbon.Runtime.Networking.Sinks.Social;
using Microsoft.Extensions.Logging;

namespace Carbon.Runtime.Composition.Steps;

/// <summary>Builds the one ledger of achievements and feeds it from the worlds and the guilds.</summary>
internal static class AchievementStep
{
    /// <summary>Creates the ledger and fills the slots it belongs in.</summary>
    public static AchievementLedger Create(ServerContent content, ServerStores stores, ServerWorlds worlds, ChatParts chat, SocialParts social, ILogger logger)
    {
        // ADR-108: one ledger of achievements and titles for every world, fed by the worlds, friends and guilds.
        AchievementBook book = new(content.Achievements);
        AchievementAnnouncer announcer = new(new AchievementOutboundSink(worlds.Wire.Sender), chat.Notices, social.GuildChannel);
        AchievementStorage storage = new(
            book,
            announcer,
            content.Achievements,
            stores.Database.Achievements,
            new StoredAchievementHistory(stores.Database.Codex, stores.Database.Tower, content.Game.Creatures.Catalog),
            logger);
        AchievementLedger ledger = new(book, storage, announcer, worlds.Directory.DefaultWorld.Progression.StagePower.GetEquivalentStage);
        worlds.Shared.Achievements.Set(ledger);
        worlds.Shared.AchievementStorage.Set(storage);
        social.Achievements = ledger;
        return ledger;
    }
}
