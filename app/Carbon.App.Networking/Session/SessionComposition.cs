// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.App.Abstractions.Configuration.Launch;
using Carbon.App.Networking.Identity;

namespace Carbon.App.Networking.Session;

/// <summary>
/// Builds the parts of a client session, by area, and names its features in the order they are told. Only
/// <see cref="MultiplayerSession"/> and <see cref="SessionPartingList"/> take it: a part is given what it calls.
/// </summary>
internal sealed class SessionComposition
{
    public SessionComposition(ServerOptions server, PathOptions paths, TimeProvider time)
    {
        this.Core = new SessionCore(
            server,
            paths,
            time,
            (tcp, subscriptions) => this.Features!.Subscribe(tcp, subscriptions),
            (udp, subscriptions) => this.Features!.SubscribeDatagrams(udp, subscriptions),
            catalog => this.Features!.OnConfigApplied(catalog));
        this.Carried = new SessionCarried(this.Core);
        this.Services = new SessionServices(this.Core, this.Carried);
        this.Hero = new SessionHero(this.Core, this.Carried, this.Services);
        this.Scene = new SessionScene(this.Core, this.Carried, this.Services, this.Hero);
        this.Features = this.InOrder();
    }

    public SessionCore Core { get; }

    public SessionCarried Carried { get; }

    public SessionServices Services { get; }

    public SessionHero Hero { get; }

    public SessionScene Scene { get; }

    public SessionFeatures Features { get; }

    // Every feature once. Where two take the same packet the earlier one is called first: chat, achievements,
    // bounties and then the entry elsewhere all take SystemNoticeEvent. The config and mod assets come before everything.
    private SessionFeatures InOrder() => new(
        this.Core.GameData, this.Core.Refusals, this.Scene.Remotes, this.Scene.RemoteFrames, this.Scene.OtherActs, this.Scene.Blows,
        this.Carried.Inventory, this.Hero.Stats, this.Hero.StatusEffects, this.Hero.Stamina, this.Hero.Swim, this.Hero.Forge, this.Hero.LuckyWheel,
        this.Scene.MapNews, this.Scene.Construction, this.Scene.Journey, this.Scene.Sky, this.Services.Chat, this.Services.Achievements,
        this.Services.Bounties, new DismissedSession(this.Core.Connection), this.Services.Social, this.Services.Mail,
        this.Services.Auction, this.Services.Trading, this.Services.Smelting, this.Services.Chest, this.Services.Codex,
        this.Services.PlayerTrade, this.Services.Duels, this.Services.GuildWars, this.Services.Party, this.Services.Pets,
        this.Services.Death, this.Services.Fishing, this.Services.Farming, this.Services.Quests, this.Services.Treasure,
        this.Services.WorldBoss, this.Services.Season, this.Services.Tower, this.Services.Rift, this.Services.Travel,
        this.Carried.NightSleep,
        this.Services.Defence, this.Services.Lightning, this.Services.Charges);
}
