// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading.Tasks;
using Carbon.Application.Chat;
using Carbon.Application.Social;
using Carbon.Application.World;
using Carbon.Runtime.Composition.Parts;
using Carbon.Runtime.Networking.Sinks.Social;
using Microsoft.Extensions.Logging;

namespace Carbon.Runtime.Composition.Steps;

/// <summary>Builds friends and guilds, loads them and hands the guild wars their rosters.</summary>
internal static class SocialStep
{
    /// <summary>Creates and loads friends and guilds. The caller closes what comes back.</summary>
    public static async Task<SocialParts> CreateAsync(ServerStores stores, ServerWorlds worlds, ChatParts chat, ILogger logger)
    {
        WorldDirectory world = worlds.Directory;

        // ADR-060: friends and guilds route outside the world lock too; guilds are loaded once and kept in memory, and
        // the Guild chat channel asks them for its recipients. The founding cost comes from economy.json.
        SocialParts social = new(
            new SocialRules(),
            new SocialOutboundSink(worlds.Wire.Sender),
            chat.Notices,
            worlds.NameMask,
            stores.Database.Social,
            () => world.DefaultWorld.Features.Tables.Guild.CreateGold,
            blocks: chat.BlockLists,
            gold: world.SendersChat,
            logger: logger,
            vault: stores.Database.GuildVault,
            vaultWorld: world.VaultSteps,
            vaultConfig: () => world.DefaultWorld.Features.Tables.Guild,
            characters: stores.Database.Characters);
        bool ready = false;
        try
        {
            social.Load(
                await stores.Database.Social.Guilds.LoadGuildsAsync().ConfigureAwait(false),
                await stores.Database.Social.Applications.LoadGuildApplicationsAsync().ConfigureAwait(false));
            await world.OpenGuildWarsAsync(social.WarRoster, stores.Database.GuildWar).ConfigureAwait(false);
            ready = true;
            return social;
        }
        finally
        {
            if (!ready)
            {
                social.Dispose();
            }
        }
    }
}
