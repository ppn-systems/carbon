// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.App.Abstractions.World.Ports;
using Carbon.App.Hud.Build;
using Carbon.App.Hud.Character.Skills;
using Carbon.App.Hud.Chat;
using Carbon.App.Hud.Common.Toasts;
using Carbon.App.Hud.Elements;
using Carbon.App.Hud.Elements.Bars;
using Carbon.App.Hud.Elements.Notices;
using Carbon.App.Hud.Elements.Trackers;
using Carbon.App.Hud.Inventory;
using Carbon.App.Hud.Status.Clock;
using Carbon.App.Hud.Status.StatusEffects;

namespace Carbon.App.Hud.Composition;

/// <summary>
/// Every element of the HUD, named once, with the lists that say in which order each pass takes them
/// (<see cref="ElementOrder"/>). A new element is a line here.
/// </summary>
public sealed class ElementCatalog
{
    internal ElementCatalog(HudSurface surface, LandMap map, ToastFeedWidget feed, IWorldReadModel world, UnderworldSense sense)
    {
        HudState state = surface.State;
        DayNightClockWidget clock = new();
        StatusEffectStripWidget statusStrip = new();
        ChatPanelWidget chat = new(state.Chat, world, world, world, world) { Villages = map.Villages };
        HotbarWidget hotbar = new(surface.Cards, state.Reactions);
        SkillBarWidget skillBar = new(state.Reactions);
        RightColumn column = new(surface, map.Minimap, map.WorldMap, clock, statusStrip);
        this.Column = column;
        this.ChatWidget = chat;

        this.Toasts = new ToastsElement(surface, column, feed, world, world, world, world.Pets);
        this.PlayerTarget = new PlayerTargetElement(surface, world, world, world.Achievements);
        this.Connection = new ConnectionBannerElement(surface, world);
        this.LevelUp = new LevelUpBannerElement(surface, world);
        this.Achievement = new AchievementBannerElement(surface, world.Achievements);
        this.Village = new VillageBannerElement(surface, world);
        this.Underworld = sense;
        this.DeepArrival = new DeepArrivalElement(surface, sense);
        this.Target = new TargetFrameElement(surface, world, world, world);
        this.ModSync = new ModAssetSyncBannerElement(surface, () => world.ModAssetSyncProgress);
        this.WorldEvent = new WorldEventBannerElement(surface, world);
        this.SkillBar = new SkillBarElement(surface, skillBar, world);
        this.StatusStrip = new StatusEffectsElement(surface, statusStrip, world);
        this.DeathScreen = new DeathScreenElement(surface, world, world);
        this.Invitations = new InvitationElement(surface);
        this.DuelBanner = new DuelBannerElement(surface, world, world, world);
        this.RiftRun = new RiftRunElement(surface, world, world);
        PlayerFrameElement playerFrame = new(surface, world, world);
        PinnedTrackerElement pinned = new(surface, column, this.Toasts.Feed, world, world, world);
        BountyTrackerElement bounties = new(column, world, world, world.Bounties, world);
        QuestTrackerElement quests = new(column, world.Quests, world, world);
        DefenceBannerElement defence = new(surface, world);
        NightVeilElement nightVeil = new(surface, world);
        InteractPromptElement interact = new(surface, world, this.DeepArrival);
        this.Toasts.MakeRoomFor(this.LevelUp, this.Achievement, this.WorldEvent, defence, this.DuelBanner, this.Village, this.DeepArrival);

        // Every element is named here: its line in the list that says when it draws is all a new one needs.
        this.Composition = new ElementOrder
        {
            MainHud =
            [
                new UnderwaterVeilElement(surface, world),
                this.Target,
                new ClockElement(surface, clock, world),
                new MailIconElement(surface, column),
                this.PingLine = new PingLineElement(surface),
                this.Minimap = new MinimapElement(surface, new MinimapParts(map.Minimap, map.Exploration, map.Window), world, world, world, world.Quests),
                new WayArrowsElement(surface, world, world.Quests, map.Villages),
                playerFrame,
                this.PlayerTarget,
                new PetFrameElement(surface, world, world, world.Pets),
                this.Invitations,
                new TreasureTrackerElement(surface, column, world),
                new WorldBossElement(column, world),
                new GuildWarElement(surface),
                quests,
                new PartyFrameElement(surface, world),
                pinned,
                bounties,
                this.Hotbar = new HotbarElement(surface, hotbar, world, world),
                this.BuildPalette = new BuildPaletteElement(surface, new BuildPaletteWidget(), world, world, world),
                new OxygenBarElement(world),
                new JourneyBarElement(world),
                new SoakBarElement(world, world),
                this.NightSleep = new NightSleepElement(surface, world),
                this.TowerRun = new TowerRunElement(surface, world, world, world),
                this.RiftRun,
                this.SkillBar,
                new VillageSignElement(surface, world),
                new RuinWritingElement(surface, world),
                interact,
                new RestPromptElement(surface, interact, world),
                this.LevelUp,
                this.Achievement,
                this.WorldEvent,
                this.Village,
                this.DeepArrival,
                defence,
                this.DuelBanner,
                this.Chat = new ChatElement(surface, chat, world),
                this.Toasts,
                this.StatusStrip,
            ],

            LookingOn = [this.Minimap, new LookingOnElement(world), this.Chat, this.Toasts],

            // Clocks and feeds, before the GPU resources are ensured. The mod sync banner makes room for the connection
            // banner stepped before it.
            StepOrder = [nightVeil, playerFrame, this.WorldEvent, this.Connection, this.ModSync, this.LevelUp, this.Achievement, this.Village, this.DeepArrival, pinned, this.DeathScreen],
            WorldReadOrder = [this.Target, this.PlayerTarget],

            // After the column inset is applied; the skill bar starts under the status strip's last row.
            LayoutOrder = [this.StatusStrip, this.SkillBar, quests, bounties, this.DuelBanner, this.RiftRun],
            NightVeil = [nightVeil],
            DeathVeil = [new DeathVeilElement(surface)],
            DeathScreen = [this.DeathScreen],
            CoveredNotices = [this.Toasts],
            ConnectionBanner = [this.Connection],
            ModAssetSyncBanner = [this.ModSync],
        };
    }

    /// <summary>Gets the elements in the order each pass takes them.</summary>
    internal ElementOrder Composition { get; }

    /// <summary>Gets the stack of the right-hand column.</summary>
    internal RightColumn Column { get; }

    /// <summary>Gets the chat panel's widget, whose name menu is drawn over the elements.</summary>
    internal ChatPanelWidget ChatWidget { get; }

    /// <summary>Gets the fading notices.</summary>
    internal ToastsElement Toasts { get; }

    /// <summary>Gets the targeted player's frame.</summary>
    internal PlayerTargetElement PlayerTarget { get; }

    /// <summary>Gets the server link banner.</summary>
    internal ConnectionBannerElement Connection { get; }

    /// <summary>Gets the realm breakthrough banner.</summary>
    internal LevelUpBannerElement LevelUp { get; }

    /// <summary>Gets the achievement banner.</summary>
    internal AchievementBannerElement Achievement { get; }

    /// <summary>Gets the banner of a village entered.</summary>
    internal VillageBannerElement Village { get; }

    /// <summary>Gets what makes the underworld's mood, as the elements that show it read it.</summary>
    internal UnderworldSense Underworld { get; }

    /// <summary>Gets the name of a land of the underworld.</summary>
    internal DeepArrivalElement DeepArrival { get; }

    /// <summary>Gets the monster target frame.</summary>
    internal TargetFrameElement Target { get; }

    /// <summary>Gets the resource pack download banner.</summary>
    internal ModAssetSyncBannerElement ModSync { get; }

    /// <summary>Gets the night event banner.</summary>
    internal WorldEventBannerElement WorldEvent { get; }

    /// <summary>Gets the invitation cards.</summary>
    internal InvitationElement Invitations { get; }

    /// <summary>Gets a duel's banner.</summary>
    internal DuelBannerElement DuelBanner { get; }

    /// <summary>Gets the skill bar and its hit-test.</summary>
    public SkillBarElement SkillBar { get; }

    /// <summary>Gets the status effect strip and its clicks.</summary>
    public StatusEffectsElement StatusStrip { get; }

    /// <summary>Gets the death screen and its button rectangles.</summary>
    public DeathScreenElement DeathScreen { get; }

    /// <summary>Gets the sleep button and its click.</summary>
    public NightSleepElement NightSleep { get; }

    /// <summary>Gets the rift run display and its Leave button.</summary>
    public RiftRunElement RiftRun { get; }

    /// <summary>Gets the minimap and its hit-tests.</summary>
    public MinimapElement Minimap { get; }

    /// <summary>Gets the hotbar and its hit-test.</summary>
    public HotbarElement Hotbar { get; }

    /// <summary>Gets the creative build palette and its clicks.</summary>
    public BuildPaletteElement BuildPalette { get; }

    /// <summary>Gets the tower run display and its Leave button.</summary>
    public TowerRunElement TowerRun { get; }

    /// <summary>Gets the ping line.</summary>
    internal PingLineElement PingLine { get; }

    /// <summary>Gets the chat panel and its clicks.</summary>
    public ChatElement Chat { get; }
}
