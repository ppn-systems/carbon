// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Entities.Duels;
using Carbon.Desktop.Networking.Commerce;
using Carbon.Desktop.Networking.Configuration;
using Carbon.Desktop.Networking.Crafting;
using Carbon.Desktop.Networking.Player;
using Carbon.Desktop.Networking.World;
using System;

namespace Carbon.Desktop.Networking.Session;

/// <summary>What the hero does: moves, fights, gathers, grows and works at a station.</summary>
internal sealed class SessionHero
{
    public InventoryRequests BagRequests { get; }

    public LocomotionSession Locomotion { get; }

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
        this.Locomotion = new LocomotionSession(
            world, avatar, local, data.Items, bag, core.StatusEffects, feedback,
            services.Death,
            () => services.Duels.Current is { Phase: DuelPhase.Countdown or DuelPhase.Fighting });
        services.Death.LookedOn += () =>
        {
            lock (world.Gate)
            {
                this.Locomotion.SyncCreativePhysicsLocked();
            }
        };
        this.CreativeFlight = new CreativeFlightRequest(world, avatar, local, this.Locomotion, core.Connection, core.Commands);
        this.Replay = new CorrectionReplay(world, avatar, core.Correction, core.StatusEffects, this.Locomotion);
        this.Movement = new MovementSession(
            world, avatar, carried.Action, this.Replay,
            new PaceForecast(local, core.StatusEffects, this.Locomotion, bag, data),
            new MovementInput(core.Commands, () => core.Connection.IsConnected));
        this.Stats = new LocalStatsSession(world, avatar, local, data.Items, bag, this.Locomotion, feedback);
        HeldItemRules held = new(world, local, bag, data.Items, data.Foods, data.Skills, feedback);
        AimedAttack attack = new(world, avatar, world.Entities.Target, core.Commands);
        this.Hand = new HandAction(outbox, this.Locomotion, held, services.Fishing, world, carried.Acts, attack);
        this.SkillCast = new SkillCast(
            outbox, this.Locomotion, new SkillCastRules(world, local, core.StatusEffects, data.Skills, feedback), carried.Acts, attack, feedback);
        this.Gathering = new Gathering(outbox, this.Locomotion, held, world, avatar, carried.Acts, core.Commands);
        this.Growth = new GrowthSession(world, local, data.Progression, bag, data.Items, outbox, core.Commands, feedback);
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
