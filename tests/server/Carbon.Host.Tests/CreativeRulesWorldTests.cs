// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Abstractions.Permissions;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.World;
using Carbon.Application.Permissions;
using Carbon.Application.World;
using Carbon.Application.World.Creative;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Contracts.Common.Characters;
using Carbon.Contracts.Common.Sidecar;
using Carbon.Economy;
using Carbon.Host.Tests.ScriptedRun;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Serialization;
using Carbon.Simulation.ECS.Components;
using Carbon.Testing;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>
/// Creative Mode as the player meets it (ADR-078): who is creative on entry and after the cheat lock moves, what the three
/// hands on the bag change and tell, and flight that starts or ends in the air.
/// </summary>
public sealed class CreativeRulesWorldTests
{
    private const ulong Conn = 41UL;
    private const ulong PartnerConn = 42UL;
    private const CharacterTraits Fresh = CharacterTraits.None;
    private const CharacterTraits Old = CharacterTraits.StarterLoadoutGranted;
    private const CharacterTraits Creative = Old | CharacterTraits.CreativeMode;
    private const CharacterTraits Flying = Creative | CharacterTraits.CreativeFlying;

    private static readonly GameEconomy s_economy = GameEconomy.LoadFromDirectory(GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)!);

    // singleplayer, cheats allowed, the world's mode, role allows, saved traits -> creative, flying
    [Theory]
    [InlineData(true, false, GameMode.Survival, true, Flying, false, false)]
    [InlineData(true, false, GameMode.Creative, true, Old, true, false)]
    [InlineData(true, false, GameMode.Creative, true, Flying, true, true)]
    [InlineData(true, false, GameMode.Creative, true, Old | CharacterTraits.CreativeFlying, true, true)]
    [InlineData(true, false, GameMode.Creative, false, Flying, true, true)]
    [InlineData(true, true, GameMode.Creative, true, Fresh, true, false)]
    [InlineData(true, true, GameMode.Creative, true, CharacterTraits.CreativeFlying, true, false)]
    [InlineData(true, true, GameMode.Creative, true, Old, false, false)]
    [InlineData(true, true, GameMode.Creative, true, Flying, true, true)]
    [InlineData(true, true, GameMode.Survival, true, Fresh, false, false)]
    [InlineData(true, true, GameMode.Survival, true, CharacterTraits.CreativeMode, true, false)]
    [InlineData(true, true, GameMode.Survival, false, Creative, true, false)]
    [InlineData(true, true, GameMode.Survival, true, Old | CharacterTraits.CreativeFlying, false, false)]
    [InlineData(false, false, GameMode.Creative, true, Old, false, false)]
    [InlineData(false, false, GameMode.Creative, true, Fresh, false, false)]
    [InlineData(false, false, GameMode.Survival, true, Creative, true, false)]
    [InlineData(false, false, GameMode.Survival, true, Flying, true, true)]
    [InlineData(false, true, GameMode.Creative, true, Old | CharacterTraits.CreativeFlying, false, false)]
    [InlineData(false, false, GameMode.Survival, false, Flying, false, false)]
    [InlineData(false, true, GameMode.Creative, false, Creative, false, false)]
    public void Entry_DecidesCreativeAndFlight(
        bool singleplayer, bool cheats, GameMode mode, bool roleAllows, CharacterTraits saved, bool creative, bool flying)
    {
        Fixture f = new(singleplayer, cheats, mode, roleAllows);

        PlayerState state = f.Enter(Conn, saved);

        (state.IsCreative, state.IsCreativeFlying).Should().Be((creative, flying));
        f.World.Simulation.Entities.HasComponent<CreativeModeComponent>(state.Entity).Should().Be(creative);
        f.World.Simulation.Entities.GetCollider(state.Entity).Mask.Should().Be(
            flying ? 0U : uint.MaxValue & ~Carbon.Physics.Obstacles.TerrainMask.DeepWater);
    }

    [Theory]
    [InlineData(false, GameMode.Survival, GameMode.Creative, OpStatus.Forbidden, true, true, true)]
    [InlineData(false, GameMode.Creative, GameMode.Survival, OpStatus.Forbidden, true, true, true)]
    [InlineData(false, GameMode.Survival, null, OpStatus.Ok, false, false, false)]
    [InlineData(false, GameMode.Survival, GameMode.Survival, OpStatus.Ok, false, false, false)]
    [InlineData(false, GameMode.Creative, null, OpStatus.Ok, true, true, false)]
    [InlineData(true, GameMode.Survival, null, OpStatus.Ok, true, true, true)]
    [InlineData(true, GameMode.Survival, GameMode.Survival, OpStatus.Ok, false, false, true)]
    [InlineData(true, GameMode.Survival, GameMode.Creative, OpStatus.Ok, true, false, true)]
    public void ChangeOfTheLock_SwitchesEveryone(
        bool allowCheats, GameMode mode, GameMode? requested, OpStatus expected, bool creative, bool flying, bool god)
    {
        Fixture f = new(singleplayer: true, cheats: true, GameMode.Survival);
        PlayerState flyer = f.Enter(Conn, Flying);
        PlayerState walker = f.Enter(PartnerConn, Old);
        flyer.IsGodMode = true;

        OpStatus status = f.World.Features.CreativeModes.EnforceSingleplayerPolicy(allowCheats, mode, requested);

        status.Should().Be(expected);
        (flyer.IsCreative, flyer.IsCreativeFlying, flyer.IsGodMode).Should().Be((creative, flying, god));
        bool walkerCreative = status == OpStatus.Ok && (!allowCheats ? mode == GameMode.Creative : requested == GameMode.Creative);
        (walker.IsCreative, walker.IsCreativeFlying).Should().Be((walkerCreative, false));
    }

    [Fact]
    public void BecomingCreative_RefillsTheBody_AndEndingItLeavesItSolid()
    {
        Fixture f = new(singleplayer: true, cheats: true, GameMode.Survival);
        PlayerState state = f.Enter(Conn, Old);
        HealthComponent health = f.World.Simulation.Entities.GetHealth(state.Entity);
        f.World.Simulation.Entities.SetHealth(state.Entity, new HealthComponent(1f, health.Max));

        f.World.Features.CreativeModes.EnforceSingleplayerPolicy(allowCheats: true, GameMode.Survival, GameMode.Creative).Should().Be(OpStatus.Ok);

        f.World.Simulation.Entities.GetHealth(state.Entity).Current.Should().Be(health.Max);
        state.SourceCharacter.Flags.Should().HaveFlag(CharacterTraits.CreativeMode);
    }

    [Fact]
    public async Task AddToBag_MergesIntoThePartialStacksAndSpillsIntoTheFreeSlots()
    {
        Fixture f = new(singleplayer: true, cheats: true, GameMode.Creative);
        uint wood = f.Id("wood_log");
        int max = f.Rules.GetMaxStackSize(wood);
        PlayerState state = f.Enter(Conn, Creative, bag => bag.SetSlot(1, new ItemSlot(wood, max - 3)));

        (await f.CreativeAsync(wood, (ushort)max, 0, CreativeInventoryOp.AddToBag).ConfigureAwait(true)).Should().Be(OpStatus.Ok);

        state.Inventory.GetSlot(0).Should().Be(new ItemSlot(wood, max - 3));
        state.Inventory.GetSlot(1).Should().Be(new ItemSlot(wood, max));
        f.Told().Should().BeEquivalentTo([(0, wood, max - 3), (1, wood, max)]);
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(60000, 99999)]
    public async Task AddToBag_ClampsTheQuantityToOneStack(int asked, int largest)
    {
        Fixture f = new(singleplayer: true, cheats: true, GameMode.Creative);
        uint wood = f.Id("wood_log");
        _ = f.Enter(Conn, Creative);

        (await f.CreativeAsync(wood, (ushort)asked, 0, CreativeInventoryOp.AddToBag).ConfigureAwait(true)).Should().Be(OpStatus.Ok);

        f.Told().Should().Equal((0, wood, Math.Min(largest, f.Rules.GetMaxStackSize(wood))));
    }

    [Fact]
    public async Task AddToBag_OfSomethingThatWears_ComesAtFullDurabilityInOneSlot()
    {
        Fixture f = new(singleplayer: true, cheats: true, GameMode.Creative);
        uint pick = f.Id("stone_pickaxe");
        PlayerState state = f.Enter(Conn, Creative);

        (await f.CreativeAsync(pick, 5, 0, CreativeInventoryOp.AddToBag).ConfigureAwait(true)).Should().Be(OpStatus.Ok);

        state.Inventory.GetSlot(0).Should().Be(f.Rules.FreshStack(pick, 1));
        state.Inventory.GetSlot(1).IsEmpty.Should().BeTrue();
    }

    [Fact]
    public async Task AddToBag_WithAFullBag_ChangesAndTellsNothing()
    {
        Fixture f = new(singleplayer: true, cheats: true, GameMode.Creative);
        uint pick = f.Id("stone_pickaxe");
        uint wood = f.Id("wood_log");
        _ = f.Enter(Conn, Creative, bag =>
        {
            for (int i = 0; i < PlayerInventoryLayout.BagLimit; i++)
            {
                bag.SetSlot(i, f.Rules.FreshStack(pick, 1));
            }
        });

        (await f.CreativeAsync(wood, 5, 0, CreativeInventoryOp.AddToBag).ConfigureAwait(true)).Should().Be(OpStatus.InventoryFull);

        f.Told().Should().BeEmpty();
    }

    [Theory]
    [InlineData((int)CreativeInventoryOp.AddToBag, "none", 0)]
    [InlineData((int)CreativeInventoryOp.AddToBag, "unknown", 0)]
    [InlineData((int)CreativeInventoryOp.SetSlot, "unknown", 0)]
    [InlineData((int)CreativeInventoryOp.SetSlot, "wood_log", PlayerInventoryLayout.TotalCapacity)]
    [InlineData((int)CreativeInventoryOp.SetSlot, "wood_log", PlayerInventoryLayout.HeadSlot)]
    public async Task ACreativeCommandThatCannotBeDone_IsInvalidAndChangesNothing(int operation, string item, int slot)
    {
        Fixture f = new(singleplayer: true, cheats: true, GameMode.Creative);
        uint itemId = item switch { "none" => 0U, "unknown" => 60000U, _ => f.Id(item) };
        _ = f.Enter(Conn, Creative);

        (await f.CreativeAsync(itemId, 1, (ushort)slot, (CreativeInventoryOp)operation).ConfigureAwait(true)).Should().Be(OpStatus.Invalid);

        f.Told().Should().BeEmpty();
    }

    [Fact]
    public async Task SetSlot_TellsTheSlotItSet_EvenWhenItHeldTheSame_AndAnEmptiedOneOnlyIfItHeldSomething()
    {
        Fixture f = new(singleplayer: true, cheats: true, GameMode.Creative);
        uint wood = f.Id("wood_log");
        int max = f.Rules.GetMaxStackSize(wood);
        _ = f.Enter(Conn, Creative);

        (await f.CreativeAsync(wood, 60000, 12, CreativeInventoryOp.SetSlot).ConfigureAwait(true)).Should().Be(OpStatus.Ok);
        (await f.CreativeAsync(wood, 60000, 12, CreativeInventoryOp.SetSlot).ConfigureAwait(true)).Should().Be(OpStatus.Ok);
        (await f.CreativeAsync(wood, 0, 12, CreativeInventoryOp.SetSlot).ConfigureAwait(true)).Should().Be(OpStatus.Ok);
        (await f.CreativeAsync(0U, 1, 12, CreativeInventoryOp.SetSlot).ConfigureAwait(true)).Should().Be(OpStatus.Ok);

        f.Told().Should().Equal((12, wood, max), (12, wood, max), (12, 0U, 0));
    }

    [Theory]
    [InlineData("leather_cap", PlayerInventoryLayout.HeadSlot, true)]
    [InlineData("stone_pickaxe", 0, true)]
    [InlineData("stone_pickaxe", 1, false)]
    public async Task SetSlot_ShowsWhatIsWornOrInTheHand(string item, int slot, bool shown)
    {
        Fixture f = new(singleplayer: true, cheats: true, GameMode.Creative);
        uint itemId = f.Id(item);
        PlayerState state = f.Enter(Conn, Creative);
        f.Sink.EquipmentChanges.Clear();

        (await f.CreativeAsync(itemId, 1, (ushort)slot, CreativeInventoryOp.SetSlot).ConfigureAwait(true)).Should().Be(OpStatus.Ok);

        state.Inventory.GetSlot(slot).Should().Be(f.Rules.FreshStack(itemId, 1));
        (f.Sink.EquipmentChanges.Count > 0).Should().Be(shown);
    }

    [Fact]
    public async Task ClearBackpack_EmptiesTheBagAndKeepsWhatIsWorn_InSlotOrder()
    {
        Fixture f = new(singleplayer: true, cheats: true, GameMode.Creative);
        uint wood = f.Id("wood_log");
        uint cap = f.Id("leather_cap");
        PlayerState state = f.Enter(Conn, Creative, bag =>
        {
            bag.SetSlot(20, new ItemSlot(wood, 2));
            bag.SetSlot(3, new ItemSlot(wood, 1));
            bag.SetSlot(PlayerInventoryLayout.HeadSlot, f.Rules.FreshStack(cap, 1));
        });

        (await f.CreativeAsync(0U, 0, 0, CreativeInventoryOp.ClearBackpack).ConfigureAwait(true)).Should().Be(OpStatus.Ok);
        (await f.CreativeAsync(0U, 0, 0, CreativeInventoryOp.ClearBackpack).ConfigureAwait(true)).Should().Be(OpStatus.Ok);

        f.Told().Should().Equal((3, 0U, 0), (20, 0U, 0));
        state.Inventory.GetSlot(PlayerInventoryLayout.HeadSlot).ItemId.Should().Be(cap);
    }

    [Fact]
    public async Task ACreativeCommand_DuringATrade_IsForbiddenThroughTheQueue()
    {
        Fixture f = new(singleplayer: true, cheats: true, GameMode.Creative);
        PlayerState state = f.Enter(Conn, Creative);
        PlayerState partner = f.Enter(PartnerConn, Creative);
        ValueTask<WorldMutationOutcome> request = f.World.PlayerTrade.SubmitTradeRequestAsync(Conn, partner.Session.PlayerNetworkId);
        f.World.StepFixedTick();
        _ = await request.ConfigureAwait(true);
        ValueTask<WorldMutationOutcome> response = f.World.PlayerTrade.SubmitTradeRespondAsync(PartnerConn, state.Session.PlayerNetworkId, accept: true);
        f.World.StepFixedTick();
        _ = await response.ConfigureAwait(true);
        f.World.IsBagFrozen(Conn).Should().BeTrue();
        f.Sink.SlotChanges.Clear();

        (await f.CreativeAsync(f.Id("wood_log"), 1, 0, CreativeInventoryOp.AddToBag).ConfigureAwait(true)).Should().Be(OpStatus.Forbidden);

        f.Told().Should().BeEmpty();
    }

    [Fact]
    public void Flight_TurnedOnAndOffInMidJump_TakesTheBodyFromTheArcToTheFlightHeightAndDown()
    {
        Fixture f = new(singleplayer: true, cheats: true, GameMode.Creative);
        PlayerState state = f.Enter(Conn, Creative);
        JumpComponent midJump = new() { DurationSeconds = 0.5f, ElapsedSeconds = 0.25f, PeakHeight = 20f, VisualHeight = 20f, CooldownRemaining = 0.2f };
        f.World.Simulation.Entities.SetComponent(state.Entity, in midJump);

        f.World.TrySetCreativeFlight(Conn, true).Should().Be(OpStatus.Ok);

        JumpComponent flying = f.World.Simulation.Entities.GetComponent<JumpComponent>(state.Entity);
        (flying.DurationSeconds, flying.ElapsedSeconds, flying.CooldownRemaining).Should().Be((0f, 0f, 0f));
        (flying.PreviousVisualHeight, flying.VisualHeight).Should().Be((20f, CreativeColliders.FlightVisualHeight));
        f.World.Simulation.Entities.GetCollider(state.Entity).Mask.Should().Be(0U);

        f.World.TrySetCreativeFlight(Conn, false).Should().Be(OpStatus.Ok);

        JumpComponent walking = f.World.Simulation.Entities.GetComponent<JumpComponent>(state.Entity);
        (walking.PreviousVisualHeight, walking.VisualHeight).Should().Be((CreativeColliders.FlightVisualHeight, 0f));
        f.World.Simulation.Entities.GetCollider(state.Entity).Mask.Should().NotBe(0U);
    }

    private sealed class Fixture
    {
        private readonly bool _roleAllows;
        private readonly ConnectionRoleTracker _roles = new(new RoleCommandAuthorization(RoleCatalog.CreateDefault()));

        public Fixture(bool singleplayer, bool cheats, GameMode mode, bool roleAllows = true)
        {
            _roleAllows = roleAllows;
            ISingleplayerCheatsOverride allow = Substitute.For<ISingleplayerCheatsOverride>();
            allow.IsOwner(Arg.Any<ulong>()).Returns(true);
            allow.IsSingleplayerAllowCheatsEnabled.Returns(cheats);
            this.World = TestWorld.Create(this.Sink, d => d with
            {
                Economy = s_economy,
                SingleplayerMode = singleplayer,
                SingleplayerDefaultGameMode = mode,
                SingleplayerCheatsOverride = allow,
                RoleTracker = _roles,
            });
        }

        public RecordingOutboundSink Sink { get; } = new();

        public AuthoritativeWorld World { get; }

        public ItemRules Rules => s_economy.ItemRules;

        public uint Id(string code) => this.Rules.ItemCatalog.ResolveId(code);

        public PlayerState Enter(ulong connection, CharacterTraits traits, Action<InventoryContainer>? fill = null)
        {
            _ = _roles.RegisterSession(connection, Guid.NewGuid(), $"Hero{connection}", _roleAllows ? "gm" : "player");
            InventoryContainer bag = new(PlayerInventoryLayout.TotalCapacity);
            fill?.Invoke(bag);
            Vector2 at = this.World.DefaultSpawnWorldPosition;
            CharacterRecord hero = new(
                Guid.NewGuid(), Guid.NewGuid(), $"Hero{connection}", Power: 500UL, Look: default, PositionX: at.X, PositionY: at.Y,
                CurrentHealth: 100f, MaxHealth: 100f, SelectedHotbarSlot: 0, InventoryBlob: InventoryBinaryCodec.Serialize(bag),
                UpdatedAtUtc: ManualClock.DefaultStart, Flags: traits);
            this.World.TryEnterWorld(connection, hero).Status.Should().Be(OpStatus.Ok);
            this.World.StepFixedTick();
            this.Sink.SlotChanges.Clear();
            return ScriptStage.State(this.World, connection);
        }

        public async Task<OpStatus> CreativeAsync(uint itemId, ushort quantity, ushort slot, CreativeInventoryOp operation)
        {
            ValueTask<WorldMutationOutcome> pending = this.World.SubmitCreativeSpawnItemAsync(Conn, (ushort)itemId, quantity, slot, operation);
            this.World.StepFixedTick();
            return (await pending.ConfigureAwait(false)).Status;
        }

        public IEnumerable<(int Slot, uint Item, int Quantity)> Told() =>
            this.Sink.SlotChanges.Where(c => c.ConnectionId == Conn).Select(c => ((int)c.SlotIndex, c.ItemId, c.Quantity)).ToList();
    }
}
