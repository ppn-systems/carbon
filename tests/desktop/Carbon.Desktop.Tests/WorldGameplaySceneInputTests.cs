// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using Carbon.App.Abstractions.Catalogs;
using Carbon.App.Abstractions.Chat;
using Carbon.App.Abstractions.Configuration;
using Carbon.App.Abstractions.Configuration.Input;
using Carbon.App.Abstractions.Configuration.Profiles;
using Carbon.App.Abstractions.Configuration.Servers;
using Carbon.App.Abstractions.Configuration.Synced;
using Carbon.App.Abstractions.Identity;
using Carbon.App.Abstractions.Localization;
using Carbon.App.Abstractions.Session;
using Carbon.App.Abstractions.Singleplayer;
using Carbon.App.Abstractions.World;
using Carbon.App.Abstractions.World.Economy;
using Carbon.App.Abstractions.World.Exploration;
using Carbon.App.Abstractions.World.Views;
using Carbon.App.Audio.Playback;
using Carbon.App.Hud.Common.Frames;
using Carbon.App.Hud.Elements;
using Carbon.App.Hud.Inventory;
using Carbon.App.VectorArt;
using Carbon.Contracts.Common.Worlds;
using Carbon.Contracts.Maps.Building;
using Carbon.Contracts.Social.Chat;
using Carbon.App.Gameplay.Interaction;
using Carbon.App.Menu;
using Carbon.App.Scenes;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.Batching.Camera;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.OpenGL.Device;
using Carbon.Graphics.Scenes.Abstractions;
using Carbon.Graphics.Windowing.Abstractions;
using Carbon.Graphics.Windowing.Input;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using Carbon.Progression.Skills;
using Carbon.Testing;
using FluentAssertions;
using NSubstitute;
using Silk.NET.OpenGL;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>
/// Characterization of the world scene's keyboard and mouse routing (hotkeys that open and close windows, Escape, and
/// the world actions taken when no window is open), written against <see cref="WorldGameplayScene"/> before that
/// routing moved out of it. The scene runs headless (its renderers create GPU resources on first draw) with a fake
/// session and fake input in a 1280×720 window.
/// </summary>
public sealed partial class WorldGameplaySceneInputTests : IDisposable
{
    // Read-only, so one of each serves every case: the generator searches for the spawn and the art is compiled once,
    // which together are most of the time of a rig. Every case still has its own world, scene and session.
    private static readonly ProceduralWorldGenerator s_generator = new(1337UL);
    private static readonly Lazy<IVectorArtLibrary?> s_art = new(static () => VectorArtLibrary.LoadOrDefault(TestMachine.Resources));

    private readonly SubstituteWorldSession _fake = new();
    private readonly GL? _gl;
    private readonly GraphicsDevice? _gpu;
    private readonly IWorldSession _session;
    private readonly IInputState _input = Substitute.For<IInputState>();
    private readonly ISceneDirector _scenes = Substitute.For<ISceneDirector>();
    private readonly SceneContext _context;
    private readonly WorldGameplayScene _scene;
    private readonly Vector2 _player;
    private readonly Camera2D _camera = new(1280f, 720f);
    private readonly ChunkWorld2D _world;
    private KeyboardSnapshot _keyboard = new(new bool[512], new bool[512]);
    private MouseSnapshot _mouse = new(Vector2.Zero, Vector2.Zero, Vector2.Zero, new bool[8], new bool[8]);

    public WorldGameplaySceneInputTests()
        : this(gpu: false)
    {
    }

    // With a GPU the HUD can be laid out: its frames step only on one.
    internal WorldGameplaySceneInputTests(bool gpu)
    {
        if (gpu)
        {
            _gl = HeadlessGl.Create();
            _gpu = new GraphicsDevice(_gl);
        }

        _session = _fake.Inner;
        ChunkWorld2D world = new(s_generator);
        _world = world;
        _player = world.SpawnWorldPosition;
        _session.IsReady.Returns(true);
        _session.ChunkWorld.Returns(world);
        _session.WorldSeed.Returns(1337UL);
        _session.LocalPlayerInterpolatedPosition.Returns(_player);
        _session.RemoteEntities.Returns(new List<RemoteEntityView>());
        _input.Keyboard.Returns(_ => _keyboard);
        _input.Mouse.Returns(_ => _mouse);
        IGameWindow window = Substitute.For<IGameWindow>();
        window.Width.Returns(1280);
        window.Height.Returns(720);
        window.Input.Returns(_input);
        if (_gpu is not null)
        {
            window.Device.Returns(_gpu);
        }

        _context = new SceneContext(window, new Camera2D(1280f, 720f), _scenes);

        _flow = this.BuildFlow();
        global::Carbon.App.Abstractions.Social.ISocialSession social = Substitute.For<global::Carbon.App.Abstractions.Social.ISocialSession>();
        social.Snapshot.Returns(global::Carbon.App.Abstractions.Social.SocialSnapshot.Empty);
        _fake.Social = social;
        _scene = new WorldGameplayScene(_flow);
        _scene.Load(_context);
        _scene.Enter(_context);
    }

    private readonly MenuFlow _flow;
    private readonly string _modsDirectory = Path.Combine(Path.GetTempPath(), $"carbon-input-mods-{Guid.NewGuid():N}");
    private readonly ILocalWorldStore _worlds = Substitute.For<ILocalWorldStore>();
    private readonly ILocalWorld _localWorld = Substitute.For<ILocalWorld>();

    private HudUiState Hud => _scene.HudState;

    private MenuFlow BuildFlow(GameAudio? audio = null, PlayerFiles? files = null) => new MenuFlowBuilder
    {
        Files = files ?? PlayerFiles.InMemory(),
        Session = _fake,
        Options = new DesktopOptions(TestMachine.Paths(), TestMachine.Resources) { Paths = new(TestMachine.NewPlayerFolder(), TestMachine.FindModsFolder) { ModsDirectory = _modsDirectory, MapsDirectory = string.Empty } },
        Camera = _camera,
        Accounts = Substitute.For<IRememberedAccountStore>(),
        Servers = ServerDirectory.FromIni(null, "127.0.0.1", 7777),
        Worlds = _worlds,
        LocalWorld = _localWorld,
        Audio = audio,
        CompileArt = static overlays => overlays is { Count: > 0 } ? VectorArtLibrary.LoadOrDefault(TestMachine.Resources, overlayDirectories: overlays) : s_art.Value,
    }.Build();

    public void Dispose()
    {
        _scene.Dispose();
        _gpu?.Dispose();
        _gl?.Dispose();
        _flow.Dispose();
        _scenes.Dispose();
        ((IAsyncDisposable)_fake).DisposeAsync().AsTask().GetAwaiter().GetResult();
        _localWorld.DisposeAsync().AsTask().GetAwaiter().GetResult();
        if (Directory.Exists(_modsDirectory))
        {
            Directory.Delete(_modsDirectory, recursive: true);
        }
    }

    [Fact]
    public void Leaving_TheWorld_GivesTheWindowTheGamesNameAgain()
    {
        _context.Window.Title = "Carbon — Ann";

        _scene.Leave(_context);

        _context.Window.Title.Should().Be(GameText.Get("hud.window.app_title"));
    }

    [Fact]
    public void InventoryKey_OpensTheInventoryAndAgainClosesIt()
    {
        this.Press(Key.E);
        _scene.HudRenderer!.PlayerWindow.IsOpen.Should().BeTrue();
        _scene.HudRenderer!.PlayerWindow.ActiveTab.Should().Be(PlayerModalTab.Inventory);

        this.Press(Key.E);
        _scene.HudRenderer!.PlayerWindow.IsOpen.Should().BeFalse();
    }

    [Theory]
    [InlineData(Key.C, PlayerModalTab.Crafting)]
    public void TabKeys_OpenTheirTab(Key key, PlayerModalTab tab)
    {
        this.Press(key);

        _scene.HudRenderer!.PlayerWindow.IsOpen.Should().BeTrue();
        _scene.HudRenderer!.PlayerWindow.ActiveTab.Should().Be(tab);
    }

    [Fact]
    public void CharacterKey_Y_DoesNotOpenCharacterModal()
    {
        this.Press(Key.Y);

        _scene.HudRenderer!.PlayerWindow.IsOpen.Should().BeFalse("Character Info is only opened from Inventory [I]");
    }

    [Fact]
    public void SkillsKey_K_DoesNothing()
    {
        this.Press(Key.K);

        _scene.HudRenderer!.PlayerWindow.IsOpen.Should().BeFalse("Skills is opened from Inventory [I], not standalone K");
    }

    [Fact]
    public void Inventory_SkillsButton_WithoutClassSkillsWhileCarryingItem_PreservesCarriedItem()
    {
        _session.Growth.RaceId.Returns((ushort)99);
        _fake.Inventory[0] = new ItemSlot(StarterGameCatalog.IronSword, 1);
        this.Press(Key.E);
        PlayerModalLayout layout = PlayerModalTabs.ComputeCompactLayout(1280, 720);
        RectangleF slot0 = InventoryModalLayout.GetSlotRect(in layout, 0);
        RectangleF slot1 = InventoryModalLayout.GetSlotRect(in layout, 1);

        this.Click(MouseButton.Left, new Vector2(slot0.X + (slot0.Width * 0.5f), slot0.Y + (slot0.Height * 0.5f)));
        this.Frame();
        _scene.HudRenderer!.InventoryTab.CarriedSlot.Should().Be(0);

        RectangleF skillsBtn = InventoryModalLayout.GetSkillsButtonRect(in layout);
        this.Click(MouseButton.Left, new Vector2(skillsBtn.X + (skillsBtn.Width * 0.5f), skillsBtn.Y + (skillsBtn.Height * 0.5f)));

        _scene.HudRenderer!.PlayerWindow.IsOpen.Should().BeTrue("the failed Skills switch must leave Inventory open");
        _scene.HudRenderer!.PlayerWindow.ActiveTab.Should().Be(PlayerModalTab.Inventory);
        _scene.HudRenderer!.InventoryTab.CarriedSlot.Should().Be(0, "clicking Skills while classless must not drop the carried item");

        this.Click(MouseButton.Left, new Vector2(slot1.X + (slot1.Width * 0.5f), slot1.Y + (slot1.Height * 0.5f)));
        _session.Bag.Received(1).TryMoveInventorySlot(0, 1);
    }

    [Fact]
    public void Inventory_SortButton_AsksTheServerToSort()
    {
        this.Press(Key.E);
        PlayerModalLayout layout = PlayerModalTabs.ComputeCompactLayout(1280, 720);
        RectangleF sort = InventoryModalLayout.GetSortButtonRect(in layout);

        this.Click(MouseButton.Left, new Vector2(sort.X + (sort.Width * 0.5f), sort.Y + (sort.Height * 0.5f)));

        _session.Bag.Received(1).TrySortInventory();
        _scene.HudRenderer!.PlayerWindow.IsOpen.Should().BeTrue();
    }

    [Fact]
    public void ForgeKey_NoForgeInReach_OpensNothing()
    {
        this.Press(Key.U);

        _scene.HudRenderer!.ForgeWindow.IsOpen.Should().BeFalse();
    }

    [Fact]
    public void ForgeKey_ForgeInReach_OpensAndAgainClosesTheForge()
    {
        _session.IsNearForgeStation(Arg.Any<float>()).Returns(true);

        this.Press(Key.U);
        _scene.HudRenderer!.ForgeWindow.IsOpen.Should().BeTrue();

        this.Press(Key.U);
        _scene.HudRenderer!.ForgeWindow.IsOpen.Should().BeFalse();
    }

    [Fact]
    public void ForgeWindow_WalkingOutOfReach_Closes()
    {
        _session.IsNearForgeStation(Arg.Any<float>()).Returns(true);
        this.Press(Key.U);

        _session.IsNearForgeStation(Arg.Any<float>()).Returns(false);
        this.Frame();

        _scene.HudRenderer!.ForgeWindow.IsOpen.Should().BeFalse("the forge window closes beyond 185 px");
    }

    [Fact]
    public void Death_WhileTheChatLineIsOpen_ClosesItAndTheNextEnterRespawns()
    {
        this.Hud.Chat.BeginTypingOnTab();
        _session.Death.View.Returns(new DeathView(Contracts.Entities.Death.DeathCause.Monster, 0, "monster.wild_slime.name"));

        this.Press(Key.Enter);
        this.Watch(1.2);
        this.Press(Key.Enter);

        this.Hud.Chat.InputLine.IsTyping.Should().BeFalse();
        _session.Death.Received(1).TryRequestRespawn(Contracts.Entities.Death.RespawnMode.Sanctuary);
    }

    [Fact]
    public void Death_ThenRespawn_TracksTheDroppedGold()
    {
        _session.ActiveCharacterName.Returns("Hero");
        _session.WorldId.Returns("overworld");
        this.Frame();

        ManualClock clock = new();
        _session.Death.View.Returns(new DeathView(Contracts.Entities.Death.DeathCause.Starvation, 0, null, 500L, new LootCountdown(clock, clock.GetTimestamp(), 300)));
        this.Frame();
        _session.Death.View.Returns((DeathView?)null);
        this.Frame();

        _scene.HudRenderer!.Map.Exploration.Map.Way.LootTrail.Should().NotBeNull();
    }

    [Fact]
    public void RepairKey_OpensTheStationRepairAndAgainClosesIt()
    {
        this.Press(Key.N);
        _scene.HudRenderer!.RepairWindow.IsOpen.Should().BeTrue();

        this.Press(Key.N);
        _scene.HudRenderer!.RepairWindow.IsOpen.Should().BeFalse();
    }

    [Fact]
    public void EscapeKey_NothingOpen_OpensSettingsAndAgainClosesThem()
    {
        this.Press(Key.Escape);
        _scene.HudRenderer!.SettingsWindow.IsOpen.Should().BeTrue();

        this.Press(Key.Escape);
        _scene.HudRenderer!.SettingsWindow.IsOpen.Should().BeFalse();
    }

    [Fact]
    public void EscapeKey_WindowOpen_ClosesItWithoutOpeningSettings()
    {
        this.Press(Key.E);

        this.Press(Key.Escape);

        _scene.HudRenderer!.State.Windows.HasOpen.Should().BeFalse();
        _scene.HudRenderer!.SettingsWindow.IsOpen.Should().BeFalse();
    }

    [Fact]
    public void EscapeKey_TargetLocked_DropsTheTargetFirst()
    {
        _session.LockedTargetNetworkId.Returns(42UL);

        this.Press(Key.Escape);

        _session.Received(1).SetLockedTarget(0UL);
        _scene.HudRenderer!.SettingsWindow.IsOpen.Should().BeFalse();
    }

    [Fact]
    public void SettingsOpen_WorldKeysDoNothing()
    {
        this.Press(Key.Escape);

        this.Press(Key.Space);
        this.Press(Key.G);

        _session.DidNotReceive().TryTriggerPrimaryAction(Arg.Any<Vector2>());
        _session.DidNotReceive().TryHarvestNearbyProp();
    }

    [Fact]
    public void F1Key_TogglesTheHud()
    {
        this.Press(Key.F1);
        this.Hud.IsVisible.Should().BeFalse();

        this.Press(Key.F1);
        this.Hud.IsVisible.Should().BeTrue();
    }

    [Fact]
    public void RestAndTargetKeys_NoWindowOpen_GoToTheSession()
    {
        this.Press(Key.T);
        this.Press(Key.Tab);

        _session.Growth.Received(1).TryToggleRest();
        _session.Received(1).CycleNearestHostileTarget();
    }

    [Fact]
    public void RestAndTargetKeys_WindowOpen_AreIgnored()
    {
        this.Press(Key.E);

        this.Press(Key.T);
        this.Press(Key.Tab);

        _session.Growth.DidNotReceive().TryToggleRest();
        _session.DidNotReceive().CycleNearestHostileTarget();
    }

    [Fact]
    public void WorldKeys_NoWindowOpen_HarvestAndDemolish_AndHKeyDoesNothing()
    {
        this.Press(Key.G);
        this.Press(Key.H);
        this.Press(Key.Z);

        _session.Received(1).TryHarvestNearbyProp();
        _session.Building.DidNotReceive().TryPlaceStructure(
            Arg.Any<int>(),
            Arg.Any<int>(),
            Arg.Any<StructureKind>(),
            Arg.Any<StructureRotation>());
        _session.Building.Received(1).TryDemolishStructure(Arg.Any<Vector2>());
    }

    [Fact]
    public void WorldKeys_WindowOpen_AreIgnored()
    {
        this.Press(Key.E);

        this.Press(Key.Space);
        this.Press(Key.G);
        this.Press(Key.H);
        this.Press(Key.Z);

        _session.DidNotReceive().TryTriggerPrimaryAction(Arg.Any<Vector2>());
        _session.DidNotReceive().TryHarvestNearbyProp();
        _session.Building.DidNotReceive().TryPlaceStructure(
            Arg.Any<int>(),
            Arg.Any<int>(),
            Arg.Any<StructureKind>(),
            Arg.Any<StructureRotation>());
        _session.Building.DidNotReceive().TryDemolishStructure(Arg.Any<Vector2>());
    }

    [Fact]
    public void DoorKey_DoorNextToThePlayer_TogglesIt()
    {
        int tx = (int)MathF.Floor(_player.X / 32f) + 1;
        int ty = (int)MathF.Floor(_player.Y / 32f);
        StructureCatalog.LoadEmbedded().TryGet(StructureKind.WoodDoor, out StructureDefinition door).Should().BeTrue();
        StructureTile tile = door.CreateTile();
        _world.Buildings.PlaceStructure(tx, ty, in tile);

        this.Press(Key.V);

        _session.Building.Received(1).TryToggleDoor(tx, ty);
    }

    [Fact]
    public void NumberKey_SelectsThatHotbarSlot()
    {
        this.Press(Key.Number3);

        _session.Bag.Received(1).SelectHotbarSlot(2);
    }

    [Fact]
    public void ScrollDown_NoWindowOpen_SelectsTheNextHotbarSlot()
    {
        _session.SelectedHotbarSlot.Returns((byte)8);

        this.Scroll(-1f);

        _session.Bag.Received(1).SelectHotbarSlot(0);
    }

    [Fact]
    public void LeftClick_OpenGround_StrikesUnderTheCursor()
    {
        Vector2 cursor = new(640f, 300f);

        this.Click(MouseButton.Left, cursor);

        Vector2 aim = _camera.ScreenToWorld(in cursor);
        _session.Received(1).TryTriggerPrimaryAction(aim);
    }

    [Fact]
    public void LeftClick_WithAnItemTheServerWouldRefuse_SendsNothing()
    {
        SyncedSkillCatalog skills = new();
        _session.Skills.Returns(skills);
        _session.Items.Returns(new SyncedItemCatalog());
        _session.Foods.Returns(new SyncedFoodCatalog());
        _session.Growth.GetSkillRank(SkillCatalog.WhirlwindId).Returns((byte)7);
        _fake.Inventory[0] = new ItemSlot(222U, 5);

        this.Click(MouseButton.Left, new Vector2(640f, 300f));

        _session.DidNotReceiveWithAnyArgs().TryTriggerPrimaryAction(default);
    }

    [Theory]
    [InlineData("small_health_potion", 0)]
    [InlineData("scroll_whirlwind", 1)]
    public void LeftClick_InATown_SendsOnlyWhatAHandMayUseThere(string code, int sends)
    {
        SyncedItemCatalog items = new();
        items.Apply(ShippedConfig.Catalog("items", "recipes", "enhancement", "repair")).Should().BeTrue();
        _session.Items.Returns(items);
        _session.Foods.Returns(new SyncedFoodCatalog());
        _session.Skills.Returns(new SyncedSkillCatalog());
        _session.WorldKind.Returns(WorldKind.TownHub);
        _session.WorldId.Returns("skyhaven");
        _fake.Inventory[0] = new ItemSlot(items.Rules.ItemCatalog.ResolveId(code), 1);

        this.Click(MouseButton.Left, new Vector2(640f, 300f));

        _session.ReceivedWithAnyArgs(sends).TryTriggerPrimaryAction(default);
    }

    [Fact]
    public void SkillMasterWindow_ClosesOnceTheMasterIsOutOfReach()
    {
        List<RemoteEntityView> remotes = [Npc(9UL, 209, _player + new Vector2(100f, 0f))];
        _session.RemoteEntities.Returns(remotes);
        _scene.HudRenderer!.SkillMasterWindow.Open(9UL);
        this.Frame();
        _scene.HudRenderer!.SkillMasterWindow.IsOpen.Should().BeTrue("the master is in reach");

        remotes[0] = Npc(9UL, 209, _player + new Vector2(300f, 0f));
        this.Frame();

        _scene.HudRenderer!.SkillMasterWindow.IsOpen.Should().BeFalse();
    }

    [Fact]
    public void LeftClick_OnAMonster_LocksItAndStrikes()
    {
        Vector2 cursor = new(640f, 300f);
        this.Frame();
        Vector2 aim = _camera.ScreenToWorld(in cursor);
        _session.RemoteEntities.Returns(new List<RemoteEntityView> { Monster(77UL, aim + new Vector2(5f, 0f)) });

        this.Click(MouseButton.Left, cursor);

        _session.Received(1).SetLockedTarget(77UL);
        _session.Received(1).TryTriggerPrimaryAction(aim);
    }

    [Fact]
    public void LeftClick_OnTheBlacksmithInForgeReach_OpensTheForgeInsteadOfStriking()
    {
        Vector2 cursor = new(640f, 300f);
        this.Frame();
        Vector2 aim = _camera.ScreenToWorld(in cursor);
        _session.IsNearForgeStation(Arg.Any<float>()).Returns(true);
        _session.GetNpcCapabilities(Progression.Actors.WorldActorCatalog.MasterBlacksmith)
            .Returns(Progression.Actors.NpcCatalog.Embedded.GetSpec(Progression.Actors.WorldActorCatalog.MasterBlacksmith).Capabilities);
        _session.RemoteEntities.Returns(new List<RemoteEntityView> { Npc(9UL, Progression.Actors.WorldActorCatalog.MasterBlacksmith, aim + new Vector2(4f, 0f)) });

        this.Click(MouseButton.Left, cursor);

        _scene.HudRenderer!.ForgeWindow.IsOpen.Should().BeTrue("clicking a forge artisan in reach opens the forge");
        _session.DidNotReceive().TryTriggerPrimaryAction(Arg.Any<Vector2>());
    }

    [Fact]
    public void LeftClick_OnASkillMasterWhoDoesNotTrade_OpensTheTeaching()
    {
        Vector2 cursor = new(640f, 300f);
        this.Frame();
        Vector2 aim = _camera.ScreenToWorld(in cursor);
        const ushort Teacher = 901;
        _session.GetNpcCapabilities(Teacher).Returns(Progression.Actors.NpcCapabilities.SkillMaster);
        _session.RemoteEntities.Returns(new List<RemoteEntityView> { Npc(9UL, Teacher, aim + new Vector2(4f, 0f)) });

        this.Click(MouseButton.Left, cursor);

        _scene.HudRenderer!.SkillMasterWindow.IsOpen.Should().BeTrue();
        _session.DidNotReceive().TryTriggerPrimaryAction(Arg.Any<Vector2>());
    }

    [Theory]
    [InlineData(false, InteractionKind.PickUp)]
    [InlineData(true, InteractionKind.PickUpFull)]
    public void LootInReach_ThePromptSaysWhetherTheBagCanTakeIt(bool bagFull, InteractionKind expected)
    {
        _session.Items.Returns(new SyncedItemCatalog());
        _fake.Inventory.AsSpan().Fill(bagFull ? new ItemSlot(1, 1) : ItemSlot.Empty);
        _session.RemoteEntities.Returns(new List<RemoteEntityView>
        {
            new(5UL, Contracts.Entities.Presence.EntityKind.LootDrop, "Loot", _player, Vector2.Zero, 8f, 1f, 1f, ArchetypeId: 2),
        });

        InteractionController interaction = Interactions.Controller(_fake);

        interaction.Refresh().Kind.Should().Be(expected);
    }

    [Fact]
    public void RightClick_OpenGround_DemolishesUnderTheCursor()
    {
        Vector2 cursor = new(640f, 300f);

        this.Click(MouseButton.Right, cursor);

        Vector2 aim = _camera.ScreenToWorld(in cursor);
        _session.Building.Received(1).TryDemolishStructure(aim);
    }

    [Fact]
    public void AttackOnAKey_StrikesAtTheCursorAndTheLeftButtonDoesNot()
    {
        _ = _scene.Settings.Keys.Bindings.Assign(GameAction.Attack, InputBinding.Of(InputKey.H));
        Vector2 cursor = new(640f, 300f);

        this.Click(MouseButton.Left, cursor);
        _session.DidNotReceive().TryTriggerPrimaryAction(Arg.Any<Vector2>());

        this.Press(Key.H);
        _session.Received(1).TryTriggerPrimaryAction(_camera.ScreenToWorld(in cursor));
    }

    [Fact]
    public void RightClick_WhenAnActionUsesTheButton_DemolishesNothing()
    {
        _ = _scene.Settings.Keys.Bindings.Assign(GameAction.Harvest, InputBinding.Of(InputButton.Right));

        this.Click(MouseButton.Right, new Vector2(640f, 300f));

        _session.Building.DidNotReceive().TryDemolishStructure(Arg.Any<Vector2>());
        _session.Received(1).TryHarvestNearbyProp();
    }

    [Fact]
    public void ChatKey_Rebound_OpensTheCommandLine()
    {
        _ = _scene.Settings.Keys.Bindings.Assign(GameAction.Chat, InputBinding.Of(InputKey.Y));

        this.Press(Key.Y);

        this.Hud.Chat.InputLine.IsTyping.Should().BeTrue();
    }

    [Fact]
    public void SkillKey_CastsAtTheCursor()
    {
        _ = _scene.Settings.Keys.Bindings.Assign(GameAction.Skill1, InputBinding.Of(InputKey.Q));
        _fake.EquippedSkills[0] = SkillCatalog.WhirlwindId;
        this.Move(new Vector2(640f, 300f));

        this.Press(Key.Q);

        Vector2 aim = _camera.ScreenToWorld(new Vector2(640f, 300f));
        _session.Received(1).TryCastSkill(SkillCatalog.WhirlwindId, aim);
    }

    [Fact]
    public void EscapeKey_FurnaceOpen_ClosesItAndTellsTheServerOnce()
    {
        this.OpenFurnace();

        this.Press(Key.Escape);
        this.Frame();

        _scene.HudRenderer!.FurnaceWindow.Content.Should().BeNull();
        _scene.HudRenderer!.SettingsWindow.IsOpen.Should().BeFalse("Escape closed the furnace, it did not open the menu");
        _session.Smelting.Received(1).Close();
    }

    [Fact]
    public void DeathScreen_FurnaceOpen_ClosesItAndTellsTheServerOnce()
    {
        this.OpenFurnace();

        _session.Death.View.Returns(new DeathView(Contracts.Entities.Death.DeathCause.Monster, 0, "monster.wild_slime.name"));
        this.Frame();
        this.Frame();

        _scene.HudRenderer!.FurnaceWindow.Content.Should().BeNull();
        _session.Smelting.Received(1).Close();
    }

    [Fact]
    public void DeathScreen_SwallowsKeysAndClosesWindows()
    {
        this.Press(Key.E);
        _session.Death.View.Returns(new DeathView(Contracts.Entities.Death.DeathCause.Monster, 0, "monster.wild_slime.name"));

        this.Press(Key.Space);
        this.Press(Key.Escape);

        _scene.HudRenderer!.State.Windows.HasOpen.Should().BeFalse("dying closes every window");
        _scene.HudRenderer!.SettingsWindow.IsOpen.Should().BeFalse();
        _session.DidNotReceive().TryTriggerPrimaryAction(Arg.Any<Vector2>());
    }

    [Fact]
    public void BuildPaletteKey_OpensAndEscapeCloses_AndRKeyRotatesWithoutCastingSkillInBuildMode()
    {
        _fake.EquippedSkills[1] = TestSkillIds.ArcaneNovaId;
        this.Press(Key.B);
        this.Hud.BuildPalette.IsOpen.Should().BeTrue();

        this.Hud.BuildPalette.SelectStructure(StructureKind.Workbench, StructureCategory.Station);
        this.Press(Key.R);

        this.Hud.BuildPalette.Rotation.Should().Be(StructureRotation.East);
        _session.DidNotReceive().TryCastSkill(TestSkillIds.ArcaneNovaId, Arg.Any<Vector2>());

        this.Press(Key.Escape);
        this.Hud.BuildPalette.HasActiveTool.Should().BeFalse();
        this.Press(Key.Escape);
        this.Hud.BuildPalette.IsOpen.Should().BeFalse();

        // Outside build placement mode, bound skill key casts the assigned slot skill.
        _ = _scene.Settings.Keys.Bindings.Assign(GameAction.Skill2, InputBinding.Of(InputKey.R));
        this.Press(Key.R);
        _session.Received(1).TryCastSkill(TestSkillIds.ArcaneNovaId, Arg.Any<Vector2>());
    }

    [Fact]
    public void BuildPaletteOpen_NumberKeyClosesPaletteAndSelectsHotbarSlot_AndScrollDoesNotCycle()
    {
        this.Press(Key.B);
        this.Hud.BuildPalette.IsOpen.Should().BeTrue();

        this.Scroll(-1f);
        _session.Bag.DidNotReceive().SelectHotbarSlot(Arg.Any<byte>());

        this.Press(Key.Number3);
        this.Hud.BuildPalette.IsOpen.Should().BeFalse("pressing 1-9 exits build mode and restores the hotbar");
        _session.Bag.Received(1).SelectHotbarSlot(2);
    }

    [Fact]
    public void BuildPaletteOpen_ClickBottomDockedArea_HitsPaletteAndNeverSelectsHiddenHotbar()
    {
        this.Press(Key.B);
        this.Hud.BuildPalette.IsOpen.Should().BeTrue();

        // Slot 8 hotbar region now sits under the enlarged Build Palette's bottom-right Rotate button.
        this.Click(MouseButton.Left, new Vector2(880f, 680f));

        this.Hud.BuildPalette.Rotation.Should().Be(StructureRotation.East);
        _session.Bag.DidNotReceive().SelectHotbarSlot(Arg.Any<byte>());
    }

    [Fact]
    public void Inventory_CharacterDetailsButton_OpensCharacterPopupAndEscapeReturnsToInventory()
    {
        this.Press(Key.E);
        _scene.HudRenderer!.PlayerWindow.IsOpen.Should().BeTrue();
        _scene.HudRenderer!.PlayerWindow.ActiveTab.Should().Be(PlayerModalTab.Inventory);

        PlayerModalLayout layout = PlayerModalTabs.ComputeCompactLayout(1280, 720);
        RectangleF detailsBtn = InventoryModalLayout.GetCharacterDetailsButtonRect(in layout);
        this.Click(MouseButton.Left, new Vector2(detailsBtn.X + (detailsBtn.Width * 0.5f), detailsBtn.Y + (detailsBtn.Height * 0.5f)));

        _scene.HudRenderer!.PlayerWindow.IsOpen.Should().BeTrue();
        _scene.HudRenderer!.PlayerWindow.ActiveTab.Should().Be(PlayerModalTab.Character);
        _scene.HudRenderer!.PlayerWindow.ReturnToInventoryOnClose.Should().BeTrue();

        this.Press(Key.Escape);

        _scene.HudRenderer!.PlayerWindow.IsOpen.Should().BeTrue("Esc returns from Character Details popup back to Inventory");
        _scene.HudRenderer!.PlayerWindow.ActiveTab.Should().Be(PlayerModalTab.Inventory);
        _scene.HudRenderer!.PlayerWindow.ReturnToInventoryOnClose.Should().BeFalse();

        this.Press(Key.Escape);
        _scene.HudRenderer!.PlayerWindow.IsOpen.Should().BeFalse();
    }

    [Fact]
    public void CharacterInfo_BackToInventoryButton_SwitchesToInventory()
    {
        this.Press(Key.E);
        PlayerModalLayout layout = PlayerModalTabs.ComputeCompactLayout(1280, 720);
        RectangleF detailsBtn = InventoryModalLayout.GetCharacterDetailsButtonRect(in layout);
        this.Click(MouseButton.Left, new Vector2(detailsBtn.X + (detailsBtn.Width * 0.5f), detailsBtn.Y + (detailsBtn.Height * 0.5f)));

        _scene.HudRenderer!.PlayerWindow.IsOpen.Should().BeTrue();
        _scene.HudRenderer!.PlayerWindow.ActiveTab.Should().Be(PlayerModalTab.Character);

        RectangleF backBtn = PlayerModalTabs.GetBackToInventoryButtonRect(in layout);
        this.Click(MouseButton.Left, new Vector2(backBtn.X + (backBtn.Width * 0.5f), backBtn.Y + (backBtn.Height * 0.5f)));

        _scene.HudRenderer!.PlayerWindow.IsOpen.Should().BeTrue();
        _scene.HudRenderer!.PlayerWindow.ActiveTab.Should().Be(PlayerModalTab.Inventory);
        _scene.HudRenderer!.PlayerWindow.ReturnToInventoryOnClose.Should().BeFalse();
    }

    [Fact]
    public void Inventory_SkillsButton_OpensSkillsAndEscapeOrBackReturnsToInventory()
    {
        this.Press(Key.E);
        PlayerModalLayout compactLayout = PlayerModalTabs.ComputeCompactLayout(1280, 720);
        RectangleF skillsBtn = InventoryModalLayout.GetSkillsButtonRect(in compactLayout);
        this.Click(MouseButton.Left, new Vector2(skillsBtn.X + (skillsBtn.Width * 0.5f), skillsBtn.Y + (skillsBtn.Height * 0.5f)));

        _scene.HudRenderer!.PlayerWindow.IsOpen.Should().BeTrue();
        _scene.HudRenderer!.PlayerWindow.ActiveTab.Should().Be(PlayerModalTab.Skills);
        _scene.HudRenderer!.PlayerWindow.ReturnToInventoryOnClose.Should().BeTrue();

        this.Press(Key.Escape);

        _scene.HudRenderer!.PlayerWindow.IsOpen.Should().BeTrue("Esc returns from Skills popup back to Inventory");
        _scene.HudRenderer!.PlayerWindow.ActiveTab.Should().Be(PlayerModalTab.Inventory);
        _scene.HudRenderer!.PlayerWindow.ReturnToInventoryOnClose.Should().BeFalse();

        this.Click(MouseButton.Left, new Vector2(skillsBtn.X + (skillsBtn.Width * 0.5f), skillsBtn.Y + (skillsBtn.Height * 0.5f)));
        _scene.HudRenderer!.PlayerWindow.ActiveTab.Should().Be(PlayerModalTab.Skills);

        PlayerModalLayout skillsLayout = PlayerModalTabs.ComputeSkillsLayout(1280, 720);
        RectangleF backBtn = PlayerModalTabs.GetBackToInventoryButtonRect(in skillsLayout);
        this.Click(MouseButton.Left, new Vector2(backBtn.X + (backBtn.Width * 0.5f), backBtn.Y + (backBtn.Height * 0.5f)));

        _scene.HudRenderer!.PlayerWindow.IsOpen.Should().BeTrue();
        _scene.HudRenderer!.PlayerWindow.ActiveTab.Should().Be(PlayerModalTab.Inventory);
        _scene.HudRenderer!.PlayerWindow.ReturnToInventoryOnClose.Should().BeFalse();
    }

    [Fact]
    public void SpaceKey_TriggersJumpInsteadOfPrimaryAttack()
    {
        this.Press(Key.Space);

        _session.Received().Update(Arg.Any<double>(), Arg.Any<Vector2>(), Arg.Any<bool>(), true);
        _session.DidNotReceiveWithAnyArgs().TryTriggerPrimaryAction(default);
    }

    [Fact]
    public void SpaceKey_WhileHoldingLeft_JumpsWithLeftwardDirection()
    {
        bool[] down = new bool[512];
        bool[] prev = new bool[512];
        down[(int)Key.A] = true;
        prev[(int)Key.A] = true;
        down[(int)Key.Space] = true;
        _keyboard = new KeyboardSnapshot(down, prev);
        this.Frame();

        _session.Received().Update(Arg.Any<double>(), Arg.Is<Vector2>(v => v.X < 0f), Arg.Any<bool>(), true);
        _session.DidNotReceiveWithAnyArgs().TryTriggerPrimaryAction(default);
    }

    [Fact]
    public void Enter_OnTheWhisperTab_OpensTheInputLineAimedAtTheLastWhisper()
    {
        this.Hud.Chat.Add(new ChatLine { Channel = ChatChannel.Whisper, SenderName = "Ann", Text = "psst" });
        this.Hud.Chat.SelectTab(ChatTab.Whisper);

        this.Press(Key.Enter);

        this.Hud.Chat.InputLine.IsTyping.Should().BeTrue();
        this.Hud.Chat.Address.Channel.Should().Be(ChatChannel.Whisper);
        this.Hud.Chat.Address.WhisperTarget.Should().Be("Ann");
    }

    [Fact]
    public void Enter_OnAnotherTab_LeavesTheInputLineClosed()
    {
        this.Press(Key.Enter);

        this.Hud.Chat.InputLine.IsTyping.Should().BeFalse("only \"/\" opens the line there");
    }

    private static RemoteEntityView Npc(ulong id, ushort archetype, Vector2 position) =>
        new(id, Contracts.Entities.Presence.EntityKind.Npc, "Blacksmith", position, Vector2.Zero, 8f, 100f, 100f, ArchetypeId: archetype);

    private static RemoteEntityView Monster(ulong id, Vector2 position) =>
        new(id, Contracts.Entities.Presence.EntityKind.Monster, "Slime", position, Vector2.Zero, 8f, 50f, 50f);

    // The furnace the server pushed, on the player's own tile; Close() drops it as the real session does.
    private void OpenFurnace()
    {
        int x = (int)MathF.Floor(_player.X / _world.TileSize);
        int y = (int)MathF.Floor(_player.Y / _world.TileSize);
        _session.Smelting.Active.Returns(new FurnaceView(x, y, 0, 0, 0, 0, 0, 0, 0, 0, 0f, 0f, false, DateTimeOffset.UnixEpoch));
        _session.Smelting.When(s => s.Close()).Do(_ => _session.Smelting.Active.Returns((FurnaceView?)null));
        this.Frame();
        _scene.HudRenderer!.FurnaceWindow.Content.Should().NotBeNull();
    }

    private void Frame()
    {
        _scene.Update(_context, 1.0 / 60.0);
        _keyboard = new KeyboardSnapshot(new bool[512], new bool[512]);
        _mouse = new MouseSnapshot(_mouse.Position, _mouse.Position, Vector2.Zero, new bool[8], new bool[8]);
    }

    private void Press(Key key)
    {
        bool[] down = new bool[512];
        down[(int)key] = true;
        _keyboard = new KeyboardSnapshot(down, new bool[512]);
        this.Frame();
    }

    private void Move(Vector2 at)
    {
        _mouse = new MouseSnapshot(at, at, Vector2.Zero, new bool[8], new bool[8]);
        this.Frame();
    }

    private void Click(MouseButton button, Vector2 at)
    {
        _mouse = new MouseSnapshot(at, at, Vector2.Zero, new bool[8], new bool[8]);
        this.Frame();
        bool[] down = new bool[8];
        down[(int)button] = true;
        _mouse = new MouseSnapshot(at, at, Vector2.Zero, down, new bool[8]);
        this.Frame();
    }

    private void Scroll(float y)
    {
        _mouse = new MouseSnapshot(_mouse.Position, _mouse.Position, new Vector2(0f, y), new bool[8], new bool[8]);
        this.Frame();
    }
}
