// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.App.Networking.Configuration;
using Carbon.App.Networking.Core;
using Carbon.App.Networking.Core.Transport;
using Carbon.App.Networking.Economy;
using Carbon.App.Networking.Economy.Crafting;
using Carbon.App.Networking.Player;
using Carbon.App.Networking.Player.Activities;
using Carbon.App.Networking.Player.Combat;
using Carbon.App.Networking.Player.Inventory;
using Carbon.App.Networking.Player.Movement;
using Carbon.App.Networking.World;
using Carbon.Contracts.Entities.Duels;

namespace Carbon.App.Networking.Session;

/// <summary>What the hero does: moves, fights, gathers, grows and works at a station.</summary>
internal sealed class SessionHero
{
    public InventoryRequests BagRequests { get; }

    public FlightBody Body { get; }

    public Riding Riding { get; }

    public SwimSession Swim { get; }

    public StaminaSession Stamina { get; }

    public CreativeFlightRequest CreativeFlight { get; }

    public CorrectionReplay Replay { get; }

    public MovementSession Movement { get; }

    public HandAction Hand { get; }

    public SkillCast SkillCast { get; }

    public Gathering Gathering { get; }

    public GrowthSession Growth { get; }

    public LocalStatsSession Stats { get; }

    public StationSession Stations { get; }

    public ForgeSession Forge { get; }

    public ForgeResults ForgeResults { get; }

    public LuckyWheelSession LuckyWheel { get; }

    public StatusEffectSession StatusEffects { get; }

    public SessionHero(SessionCore core, SessionCarried carried, SessionServices services)
    {
        ArgumentNullException.ThrowIfNull(core);
        ArgumentNullException.ThrowIfNull(carried);
        ArgumentNullException.ThrowIfNull(services);
        GameConfigSession data = core.GameData;
        ReplicatedWorld world = core.World;
        LocalAvatar avatar = core.Avatar;
        LocalPlayerState local = core.Local;
        SessionFeedback feedback = core.Feedback;
        PacketOutbox outbox = core.Outbox;
        InventoryBag bag = carried.Bag;
        this.BagRequests = new InventoryRequests(bag, data.Items, local.Growth, outbox, core.Commands, carried.ItemNumbers, feedback);
        this.Body = new FlightBody(world, avatar, local, services.Death, services.GuildWars);
        this.Riding = new Riding(
            world, avatar, data.Items, bag, core.StatusEffects, this.Body,
            () => services.Duels.Current is { Phase: DuelPhase.Countdown or DuelPhase.Fighting });
        this.Swim = new SwimSession(world, avatar, this.Body, this.Riding);
        this.Stamina = new StaminaSession(world, local, data.Items, bag, core.StatusEffects, feedback, this.Swim);
        services.Death.LookedOn += () =>
        {
            lock (world.Gate)
            {
                this.Body.SyncPhysicsLocked();
            }
        };
        this.CreativeFlight = new CreativeFlightRequest(world, avatar, local, this.Body, core.Connection, core.Commands);
        this.Replay = new CorrectionReplay(world, avatar, core.Correction, core.StatusEffects, this.Body);
        this.Movement = new MovementSession(
            world, avatar, carried.Action, this.Replay,
            new PaceForecast(local, core.StatusEffects, this.Stamina, this.Riding, this.Body, bag, data),
            new MovementInput(core.Commands, () => core.Connection.IsConnected),
            this.Body);
        this.Stats = new LocalStatsSession(
            world, avatar, local, data.Items, bag,
            stamina =>
            {
                this.Stamina.Meter.SyncCurrent(stamina);
                this.Body.SyncPhysicsLocked();
            },
            feedback);
        HeldItemRules held = new(world, local, bag, data.Items, data.Foods, data.Skills, feedback);
        AimedAttack attack = new(world, avatar, world.Entities.Target, core.Commands);
        this.Hand = new HandAction(
            outbox,
            () => this.Body.IsDown || this.Body.IsHeldByWar || services.Fishing.IsFighting || this.Riding.IsAboardNow() || this.Riding.IsRidingNow(),
            this.Stamina,
            held,
            aim => world.ChunkWorld is { } water && services.Fishing.TryAct(aim, water),
            carried.Acts,
            attack);
        this.SkillCast = new SkillCast(
            outbox, this.Riding, this.Stamina, new SkillCastRules(world, local, core.StatusEffects, this.Body, data.Skills, feedback), carried.Acts, attack, feedback);
        this.Gathering = new Gathering(
            outbox,
            this.Riding,
            () => held.IsActionLocked || this.Stamina.RefuseSwingWhileExhausted(held.Read().Item),
            world,
            avatar,
            carried.Acts,
            core.Commands);
        this.Growth = new GrowthSession(
            world, local, new AttributeRespec(world, local, data.Progression, bag, data.Items, core.Commands, feedback), outbox, core.Commands, feedback);
        this.Stations = new StationSession(world, avatar, data.Items, data.Npcs);
        ForgeNotices forgeNotices = new(avatar, data.Items, carried.Gains, feedback);
        this.ForgeResults = new ForgeResults(bag, forgeNotices);
        this.Forge = new ForgeSession(
            outbox,
            new AnvilChecks(data.Items, bag, local.Purse, feedback),
            new AnvilRequests(outbox, this.ForgeResults, forgeNotices, carried.ItemNumbers, act => carried.Acts.Begin(act)),
            this.ForgeResults);
        this.LuckyWheel = new LuckyWheelSession(() => core.Connection.Tcp, world, avatar, data.Items, carried.ItemNumbers);
        this.StatusEffects = new StatusEffectSession(core.StatusEffects, this.Replay, world.Gate);
    }
}
