// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading.Tasks;
using Carbon.Application.Chat;
using Carbon.Application.Social;
using Carbon.Application.World;
using Carbon.Host.Networking.Sinks;
using Microsoft.Extensions.Logging;

namespace Carbon.Host.Composition;

/// <summary>Builds friends and guilds, loads them and hands the guild wars their rosters.</summary>
internal static class SocialStep
{
    /// <summary>Creates and loads friends and guilds. The caller closes what comes back.</summary>
    public static async Task<SocialParts> CreateAsync(HostStores stores, HostWorlds worlds, ChatParts chat, ILogger logger)
    {
        WorldDirectory world = worlds.Directory;

        // ADR-060: friends and guilds route outside the world lock too; guilds are loaded once and kept in memory, and
        // the Guild chat channel asks them for its recipients. The founding cost comes from economy.json.
        SocialParts social = new(
            new SocialRules(),
            new SocialOutboundSink(worlds.Wire.Sender),
            chat.Notices,
            worlds.NameMask,
            stores.Stores.Social,
            () => world.DefaultWorld.Features.Tables.Guild.CreateGold,
            blocks: chat.BlockLists,
            gold: world.SendersChat,
            logger: logger,
            vault: stores.Stores.GuildVault,
            vaultWorld: world.VaultSteps,
            vaultConfig: () => world.DefaultWorld.Features.Tables.Guild,
            characters: stores.Stores.Characters);
        bool ready = false;
        try
        {
            social.Load(
                await stores.Stores.Social.Guilds.LoadGuildsAsync().ConfigureAwait(false),
                await stores.Stores.Social.Applications.LoadGuildApplicationsAsync().ConfigureAwait(false));
            await world.OpenGuildWarsAsync(social.WarRoster, stores.Stores.GuildWar).ConfigureAwait(false);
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
