// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Threading.Tasks;
#if DEBUG
using Silk.NET.OpenGL;
#endif
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.CaptureHooks;
using Carbon.Desktop.Diagnostics;
using Carbon.Desktop.Gameplay.Auction;
using Carbon.Desktop.Gameplay.Mail;
using Carbon.Desktop.Gameplay.Bounties;
using Carbon.Desktop.Gameplay.Input;
using Carbon.Desktop.Gameplay.Interaction;
using Carbon.Desktop.Gameplay.Audio;
using Carbon.Desktop.Gameplay.Repair;
using Carbon.Desktop.Gameplay.Rifts;
using Carbon.Desktop.Gameplay.Duels;
using Carbon.Desktop.Gameplay.GuildWars;
using Carbon.Desktop.Gameplay.Parties;
using Carbon.Desktop.Gameplay.PlayerTrade;
using Carbon.Desktop.Gameplay.Treasure;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.Gameplay.Smelting;
using Carbon.Desktop.Gameplay.Storage;
using Carbon.Desktop.Gameplay.Trade;
using Carbon.Desktop.Input;
using Carbon.Desktop.Menu;
using Carbon.Desktop.Audio;
using Carbon.Desktop.Rendering.Camera;
using Carbon.Desktop.Rendering.Capture;
using Carbon.Desktop.Rendering.Feedback;
using Carbon.Desktop.Hud;
using Carbon.Desktop.Hud.Character;
using Carbon.Desktop.Hud.Chat;
using Carbon.Desktop.Rendering.World;
using Carbon.Graphics.Batching.Camera;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Scenes.Base;
using Carbon.Graphics.Scenes.Director;
using Carbon.Graphics.Windowing.Abstractions;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Hud.Settings;
using Carbon.Progression.Actors;

namespace Carbon.Desktop.Scenes;

/// <summary>
/// Primary playable 2.5D MMORPG world scene orchestrating input polling, <see cref="IWorldSession"/> updates,
/// <see cref="CameraRig2D"/> tracking, <see cref="WorldSceneRenderer"/> passes, <see cref="HudOverlayRenderer"/> HUD/Minimap,
/// modal routing, telemetry, and capture hooks.
/// </summary>
public sealed partial class WorldGameplayScene : GameScene
{
    private readonly MenuFlow _flow;
    private readonly WorldSoundProbe _soundProbe = new();
    private WorldSoundDirector? _sound;
    private readonly IWorldSession _session;
    private readonly AutoAttackDriver _autoAttack = new();
    private readonly DesktopOptions _options;
    private readonly Camera2D _camera;
    private readonly WorldSceneTelemetry _telemetry = new();

    private readonly List<(int ChunkX, int ChunkY)> _dirtyChunksScratch = new(16);
    private readonly List<HudNotice> _notificationsScratch = new(16);

    private CameraRig2D? _cameraRig;
    private WorldSceneRenderer? _worldRenderer;
    private HudOverlayRenderer? _hudRenderer;
    private readonly WindowKeyboard _windowKeyboard = new();
    private HudUiState _hudState = new(); // the HUD's window state; the renderer only reads it (audit OOP-3)
    private TradeInteraction? _trade;
    private FurnaceInteraction? _furnace;
    private ChestInteraction? _chest;
    private GuildVaultInteraction? _guildVault;
    private AuctionInteraction? _auction;
    private MailInteraction? _mail;
    private float _sinceLastSpacePress = 999f;
    private BountyBoardInteraction? _bountyBoard;
    private PlayerTradeInteraction? _playerTrade;
    private readonly TreasureInteraction _treasure = new();
    private DuelInteraction? _duels;
    private GuildWarInteraction? _guildWars;
    private PartyInteraction? _party;
    private RepairInteraction? _repair;
    private IWorldSceneCapture? _worldCapture;
    private GameplayHotkeyRouter? _hotkeys;
    private WorldInteractionInput? _worldInput;
    private WorldModalInputRouter? _modalRouter;
    private Task? _pendingLogoutTask;

    private Vector2 _mouseScreenPosition;
    private Vector2 _mouseWorldPosition;
    private int _frameCount;
    private readonly InventoryInputController _inventoryInput;
    private readonly InteractionController _interaction;
    private readonly Func<Vector2, Vector2> _worldToScreen;
    private Carbon.Graphics.Windowing.Abstractions.IInputState? _boundTextInput;
    private bool _forgePreviewStarted;
    private bool _signedOutMenuOpened;
    private float _chatBackspaceHeld;
    private int _appliedModAssetsVersion;

    /// <summary>
    /// Initializes a new instance of the <see cref="WorldGameplayScene"/> class.
    /// </summary>
    /// <param name="flow">Menu flow holding the initialized session, options and shared camera.</param>
    internal WorldGameplayScene(MenuFlow flow)
        : base("WorldGameplay")
    {
        _flow = flow ?? throw new ArgumentNullException(nameof(flow));
        IWorldSession session = flow.Session;
        DesktopOptions options = flow.Options;
        Camera2D camera = flow.Camera;
        _session = session;
        _options = options;
        _inventoryInput = new InventoryInputController(_session);
        _interaction = new InteractionController(_session);
        _camera = camera;
        _worldToScreen = world => _camera.WorldToScreen(in world);
    }

    /// <summary>Gets the HUD's window state (tests).</summary>
    internal HudUiState HudState => _hudState;

    internal HudOverlayRenderer? HudRenderer => _hudRenderer;

    /// <summary>Gets the HUD's UI settings (tests).</summary>
    internal UiSettings Settings => _hudRenderer!.Settings;

    /// <inheritdoc/>
    public override void Load(SceneContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        base.Load(context);

        _ = _flow.PollModAssetRefresh();
        _cameraRig = new CameraRig2D(_camera, _options.MacroView);
        _cameraRig.Resize(context.WindowWidth, context.WindowHeight);
        _worldRenderer = new WorldSceneRenderer(context.Device, _options, _flow.GetOrLoadVectorArt(), _flow.ModAssets);
        _appliedModAssetsVersion = _flow.ModAssetsVersion;
        _hudState = new HudUiState
        {
            IsSingleplayer = _flow.IsSingleplayer,
            LocalCheatsEnabled = _flow.IsSingleplayer && _flow.ActiveLocalWorld?.AllowCheats == true,
            LocalCheatsUsed = _flow.IsSingleplayer && (_flow.ActiveLocalWorld?.CheatsUsed == true || _flow.ActiveLocalWorld?.AllowCheats == true),
        };
        _hudRenderer = new HudOverlayRenderer(context.Device, _worldRenderer.VectorArt, _hudState, _flow.Ui);
        if (_flow.Audio is not null)
        {
            _sound = new WorldSoundDirector(_flow.Audio);
            _worldRenderer.SoundSink = _sound;
            _hudRenderer.ForgeVfx.SfxCue += _sound.OnForgeCue;
            _hudRenderer.AudioDevices = _flow.Audio.OutputDevices;
        }
        _inventoryInput.AttachHud(_hudRenderer);
        _repair = new RepairInteraction(_session, _hudState, _options, _flow.Ui);
        _furnace = new FurnaceInteraction(_session, _hudRenderer, _options);
        _chest = new ChestInteraction(_session, _hudRenderer);
        _guildVault = new GuildVaultInteraction(_session, _hudRenderer);
        _auction = new AuctionInteraction(_session, _hudRenderer);
        _mail = new MailInteraction(_session, _hudRenderer, _options);
        _bountyBoard = new BountyBoardInteraction(_session, _hudRenderer);
        _playerTrade = new PlayerTradeInteraction(_session, _hudRenderer, _options);
        if (_sound is not null)
        {
            _playerTrade.SfxCue += _sound.OnPlayerTradeCue;
        }
        _duels = new DuelInteraction(_session, _hudRenderer, _options);
        _guildWars = new GuildWarInteraction(_session, _hudRenderer, _options);
        _party = new PartyInteraction(_session, _hudRenderer, _options);
        _riftAutomation = new RiftAutomation(_session, _hudRenderer, _options);
        _worldCapture = _flow.Capture?.CreateWorldCapture(_session, _hudRenderer, _options);
        _trade = new TradeInteraction(_session, _hudRenderer, _options, this.IsTraderNpc, this.OpenForgeWindow, () => _repair.Open(RepairVenue.Blacksmith));
        _hotkeys = new GameplayHotkeyRouter(_session, _hudRenderer, _hudState, _inventoryInput, _repair, this.ToggleForgeStationModal);
        _worldInput = new WorldInteractionInput(_session, _hudRenderer, _inventoryInput, _interaction, _trade, _camera, this.OpenForgeWindow, _bountyBoard.Open);
        _modalRouter = new WorldModalInputRouter(
            _session,
            _hudRenderer,
            _hudState,
            _inventoryInput,
            _options,
            _flow,
            this.ApplyZoomPreset,
            task => _pendingLogoutTask = task);
        if (!_options.MacroView)
        {
            this.ApplyZoomPreset(_hudRenderer.Settings.CameraZoomPreset);
        }

        _worldRenderer.EnsureWorldBound(_session);

        Vector2 focusPos = _session.LocalPlayerInterpolatedPosition;
        if (_options.FocusTileX.HasValue && _options.FocusTileY.HasValue)
        {
            focusPos = new Vector2((_options.FocusTileX.Value + 0.5f) * _options.TileSize, (_options.FocusTileY.Value + 0.5f) * _options.TileSize);
        }
        else if (_options.FocusBiome is BiomeKind focusBiome)
        {
            ChunkWorld2D world = _session.ChunkWorld;
            (int sx, int sy) = world.SpawnTile;
            if (world.Generator is ProceduralWorldGenerator procGen && BiomeLocator.TryFind(procGen, focusBiome, sx, sy, 4000, out int bx, out int by))
            {
                focusPos = new Vector2((bx + 0.5f) * world.TileSize, (by + 0.5f) * world.TileSize);
                Console.WriteLine($"[Focus] {focusBiome} at tile {bx},{by}");
            }
            else
            {
                Console.WriteLine($"[Focus] No {focusBiome} tile within 4000 tiles of spawn");
            }
        }

        _cameraRig.SnapTo(focusPos);
    }

    /// <inheritdoc/>
    public override void Enter(SceneContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        base.Enter(context);
        _boundTextInput = context.Input;
        _boundTextInput.CharacterReceived += this.OnCharacterReceived;
    }

    /// <inheritdoc/>
    public override void Leave(SceneContext context)
    {
        _boundTextInput?.CharacterReceived -= this.OnCharacterReceived;
        _boundTextInput = null;

        base.Leave(context);
    }

    /// <inheritdoc/>
    public override void Update(SceneContext context, double dt)
    {
        ArgumentNullException.ThrowIfNull(context);
        base.Update(context, dt);

        if (_pendingLogoutTask is not null)
        {
            this.PollPendingLogout(context);
            return;
        }

        if (!_session.IsReady || _cameraRig is null || _worldRenderer is null || _hudRenderer is null)
        {
            return;
        }

        _ = _flow.PollModAssetRefresh();
        if (_appliedModAssetsVersion != _flow.ModAssetsVersion)
        {
            _appliedModAssetsVersion = _flow.ModAssetsVersion;
            _worldRenderer.ReloadModAssets(_flow.ModAssets, _flow.GetOrLoadVectorArt());
            _hudRenderer.UpdateVectorArt(_worldRenderer.VectorArt);
        }

        _cameraRig.Resize(context.WindowWidth, context.WindowHeight);
        DesktopInputFrame input = DesktopInputController.Poll(context.Input, _hudRenderer.Settings.SkillKeybinds);
        _hudState.PointerDown = input.LeftMouseDown;
        if (_worldCapture is not null)
        {
            input = _worldCapture.PinInput(in input);
            _worldCapture.BeforeUpdate(_frameCount);
            _mouseScreenPosition = _worldCapture.ApplyFrameAids(context.WindowWidth, context.WindowHeight, _worldRenderer.FeedbackTracker, _frameCount) ?? input.MouseScreenPosition;
        }
        else
        {
            _mouseScreenPosition = input.MouseScreenPosition;
        }
        _mouseWorldPosition = _camera.ScreenToWorld(in _mouseScreenPosition);
        _worldRenderer.PreviewDowned = _hudState.DeathPreview is not null;
        input = _windowKeyboard.Apply(in input, _session, _hudRenderer, _hudState, context.WindowWidth, context.WindowHeight);

        if (DeathScreenInput.Handle(_session, _hudRenderer, input.ConfirmPressed && !_hudState.IsCapturingText, input.LeftClickPressed, input.MouseScreenPosition, context.WindowWidth, context.WindowHeight))
        {
            if (_hudState.HasActiveModal)
            {
                _hudState.CloseAllModals();
                _inventoryInput.ResetDragState();

                // The frame ends here, so tell the server now rather than after the respawn.
                _furnace?.Sync(_frameCount);
            }

            _session.Update(dt, Vector2.Zero, sprint: false);
            return;
        }

        bool wasSettingsOpen = _hudState.ShowSettingsModal;
        _hotkeys!.RouteEscape(in input);
        if (!wasSettingsOpen && _hudState.ShowSettingsModal)
        {
            _hudRenderer.ModSettings.Load(
                _options.ResolveEffectiveModsDirectory(),
                _session.ServerModAssets?.ServerMods ?? [],
                _session.IsConnected);
        }

        _trade?.Sync(_frameCount);
        _furnace?.Sync(_frameCount);
        _chest?.Sync();
        if (!_hudState.IsSingleplayer)
        {
            _guildVault?.Sync();
            _auction?.Sync();
        }

        _bountyBoard?.Sync();
        _mail?.Sync((float)dt);
        _mail?.Automate(_frameCount);
        if (!_hudState.IsSingleplayer)
        {
            _playerTrade?.Sync(_frameCount);
            _hudState.TreasureConfirmingGiveUp = _treasure.IsConfirmingGiveUp(_hudState.FrameTime);
            _duels?.Sync(_frameCount);
            _guildWars?.Sync(_frameCount);
            _party?.Sync(_frameCount);
            _riftAutomation?.Step(_frameCount);
        }

        _repair?.Update((float)dt, _frameCount);

        // One target per frame: the E prompt is drawn over it and E acts on it (InteractionController).
        _ = _interaction.Refresh();
        if (_hudState.ShowSettingsModal)
        {
            _ = _hudRenderer.SettingsWindow.HandleSettingsScroll(input.ScrollSlotDelta, input.MouseScreenPosition, context.WindowWidth, context.WindowHeight);
            _modalRouter!.HandleSettingsModalClick(in input, context.WindowWidth, context.WindowHeight);

            // Another window's key switches to it from the pause menu too; the HUD stays as it is under a menu.
            _hotkeys!.RouteToggles(input with { ToggleHudPressed = false });
            _flow.Audio?.Apply(_hudRenderer.Settings);
            _session.Update(dt, Vector2.Zero, sprint: false);
            return;
        }

        bool chatUsedClick = this.RouteChatInput(in input, context.WindowWidth, context.WindowHeight, (float)dt);
        if (input.LeftClickPressed && _hudState.HasActiveModal)
        {
            _flow.Audio?.Click();
        }

        _hotkeys!.RouteToggles(in input);
        _worldInput!.TrackMoveDirection(input.MoveDirection);

        if (_options.ForgePreview is not null && !_forgePreviewStarted)
        {
            this.StartForgePreview(_options.ForgePreview);
        }

        // Close with 10 px hysteresis beyond StationReach.NpcPx so standing right on the 175 px boundary doesn't flicker.
        if (_hudState.ShowForgeModal && _options.ForgePreview is null && _options.EnchantPreview is null && !_session.IsNearForgeStation(StationReach.NpcPx + 10f))
        {
            _hudState.ShowForgeModal = false;
        }

        if (_hudState.ShowLuckyWheelModal && !IsWithinNpcReach(_session, _hudState.LuckyWheelNpcNetworkId, StationReach.NpcPx + 10f))
        {
            _hudState.ShowLuckyWheelModal = false;
        }

        if (_hudState.ShowQuestModal && _hudState.QuestNpcNetworkId != 0UL &&
            !IsWithinNpcReach(_session, _hudState.QuestNpcNetworkId, StationReach.NpcPx + 10f))
        {
            _hudState.ShowQuestModal = false;
        }

        if (_hudState.ShowTowerModal && !IsWithinNpcReach(_session, _hudState.TowerNpcNetworkId, StationReach.NpcPx + 10f))
        {
            _hudState.ShowTowerModal = false;
        }

        if (_hudState.ShowFestivalModal && !IsWithinNpcReach(_session, _hudState.FestivalKeeperNetworkId, StationReach.NpcPx + 10f))
        {
            _hudState.ShowFestivalModal = false;
        }

        this.FollowRift();

        _modalRouter!.HandleScrollWheel(input.ScrollSlotDelta, input.MouseScreenPosition, context.WindowWidth, context.WindowHeight);

        if (!_hudState.IsCapturingText &&
            input.NumberSlotPressed is byte slotIdx)
        {
            if (_hudState.ShowPlayerModal &&
                _hudState.ActivePlayerTab == PlayerModalTab.Inventory &&
                _session.IsLocalPlayerCreative &&
                !_hudState.CreativeCatalog.IsSurvivalTab &&
                _hudRenderer is not null &&
                _hudRenderer.InventoryTab.TryHitTestCreativeCatalogItem(_session, input.MouseScreenPosition, context.WindowWidth, context.WindowHeight, out ushort catItemId, out int maxStack))
            {
                _ = _session.TryCreativeSpawnItem(
                    catItemId,
                    (ushort)Math.Clamp(input.ShiftHeld ? maxStack : 1, 1, ushort.MaxValue),
                    slotIdx,
                    Carbon.Contracts.Items.CreativeInventoryOp.SetSlot);
            }
            else if (!_inventoryInput.TryBindHoveredSlotToHotbar(slotIdx, input.MouseScreenPosition, context.WindowWidth, context.WindowHeight))
            {
                if (_hudState.BuildPalette.IsOpen)
                {
                    _hudState.BuildPalette.Close();
                }

                _session.SelectHotbarSlot(slotIdx);
            }
        }

        if (!_hudState.ShowPlayerModal || _hudState.ActivePlayerTab != PlayerModalTab.Inventory)
        {
            _hudRenderer?.InventoryDialog.Close();
        }

        if (_hudState.ShowPlayerModal)
        {
            _modalRouter.HandlePlayerModalInput(in input, context.WindowWidth, context.WindowHeight, (float)dt);
        }
        else if (_hudState.ShowForgeModal)
        {
            _modalRouter.HandleForgeModalInput(in input, context.WindowWidth, context.WindowHeight);
        }
        else if (_hudState.Trader is not null)
        {
            _trade?.HandleWindowInput(input, context.WindowWidth, context.WindowHeight);
        }
        else if (_hudState.Repair.IsOpen)
        {
            _repair?.HandleWindowInput(input, context.WindowWidth, context.WindowHeight);
        }
        else if (_hudState.Furnace is not null)
        {
            _furnace?.HandleWindowInput(input, context.WindowWidth, context.WindowHeight);
        }
        else if (_hudState.Chest is not null)
        {
            _chest?.HandleWindowInput(input, context.WindowWidth, context.WindowHeight);
        }
        else if (_hudState.GuildVault is not null)
        {
            _guildVault?.HandleWindowInput(input, context.WindowWidth, context.WindowHeight);
        }
        else if (_hudState.Auction is not null)
        {
            _auction?.HandleWindowInput(in input, context.WindowWidth, context.WindowHeight, (float)dt);
        }
        else if (_hudState.Mail is not null)
        {
            _mail?.HandleWindowInput(in input, context.WindowWidth, context.WindowHeight, (float)dt);
        }
        else if (_hudState.ShowBountyBoardModal)
        {
            _bountyBoard?.HandleWindowInput(in input, context.WindowWidth, context.WindowHeight);
        }
        else if (_hudState.ShowSkillMasterModal)
        {
            if (input.LeftClickPressed)
            {
                _ = _hudRenderer?.Input.HandleWindowClick(HudModalKind.SkillMaster, _session, _session, _session.Trading, input.MouseScreenPosition, context.WindowWidth, context.WindowHeight);
            }
        }
        else if (_hudState.ShowLuckyWheelModal)
        {
            if (input.LeftClickPressed)
            {
                _ = _hudRenderer?.Input.HandleWindowClick(HudModalKind.LuckyWheel, _session, _session, null, input.MouseScreenPosition, context.WindowWidth, context.WindowHeight);
            }
        }
        else if (_hudState.ShowRiftModal)
        {
            if (input.LeftClickPressed)
            {
                _ = _hudRenderer?.Input.HandleWindowClick(HudModalKind.Rift, _session, _session, null, input.MouseScreenPosition, context.WindowWidth, context.WindowHeight);
            }
        }
        else if (_hudState.ShowTowerModal)
        {
            if (input.LeftClickPressed)
            {
                _ = _hudRenderer?.Input.HandleWindowClick(HudModalKind.Tower, _session, _session, null, input.MouseScreenPosition, context.WindowWidth, context.WindowHeight);
            }
        }
        else if (_hudState.ShowPetModal)
        {
            if (input.LeftClickPressed)
            {
                _ = _hudRenderer?.Input.HandleWindowClick(HudModalKind.Pets, _session, _session, null, input.MouseScreenPosition, context.WindowWidth, context.WindowHeight);
            }
        }
        else if (_hudState.ShowQuestModal)
        {
            if (input.LeftClickPressed)
            {
                _ = _hudRenderer?.Input.HandleWindowClick(HudModalKind.Quests, _session, _session, null, input.MouseScreenPosition, context.WindowWidth, context.WindowHeight);
            }
        }
        else if (_hudState.ShowFestivalModal)
        {
            if (input.LeftClickPressed)
            {
                _ = _hudRenderer?.Input.HandleWindowClick(HudModalKind.Festival, _session, _session, null, input.MouseScreenPosition, context.WindowWidth, context.WindowHeight);
            }
        }
        else if (_hudState.ShowCodexModal)
        {
            if (input.LeftClickPressed)
            {
                _ = _hudRenderer?.Input.HandleWindowClick(HudModalKind.Codex, _session, _session, null, input.MouseScreenPosition, context.WindowWidth, context.WindowHeight);
            }
        }
        else if (!_hudState.IsSingleplayer && _hudState.PlayerTrade is not null)
        {
            _playerTrade?.HandleWindowInput(in input, context.WindowWidth, context.WindowHeight);
        }
        else if (_hudState.ShowWorldMapModal)
        {
            _modalRouter.HandleWorldMapModalInput(in input, context.WindowWidth, context.WindowHeight, (float)dt);
        }
        else if (!_hudState.IsSingleplayer && _hudState.ShowSocialModal)
        {
            _modalRouter.HandleSocialModalInput(in input, context.WindowWidth, context.WindowHeight, (float)dt);
        }
        else if (!_hudState.Chat.IsTyping && !chatUsedClick &&
            !(input.LeftClickPressed && _hudRenderer?.RiftRunDisplay.HandleRiftRunClick(_session, _session, input.MouseScreenPosition, context.WindowWidth) == true) &&
            !(input.LeftClickPressed && _hudRenderer?.TowerRunDisplay.HandleTowerRunClick(_session, _session, input.MouseScreenPosition, context.WindowWidth) == true) && (_hudState.IsSingleplayer ||
            (_party?.HandleHudClick(in input, context.WindowWidth, context.WindowHeight) != true &&
            _guildWars?.HandleHudClick(in input, context.WindowWidth, context.WindowHeight) != true &&
            _duels?.HandleHudClick(in input, context.WindowWidth, context.WindowHeight) != true &&
            _playerTrade?.HandleHudClick(in input, context.WindowWidth, context.WindowHeight) != true)) &&
            !this.HandleTreasureClick(in input, context.WindowWidth, context.WindowHeight))
        {
            _worldInput!.Handle(in input, _mouseWorldPosition, context.WindowWidth, context.WindowHeight);
        }

        _modalRouter.HandleCarriedDrop(in input);

        if (!_hudState.IsCapturingText && input.ToggleDebugPressed)
        {
            _worldRenderer.ShowDebugOverlay = !_worldRenderer.ShowDebugOverlay;
            Console.WriteLine($"[Debug] Solid collision overlay: {(_worldRenderer.ShowDebugOverlay ? "ON" : "OFF")}");
        }

        if (!_hudState.IsCapturingText && input.ScreenshotPressed)
        {
            CaptureManualScreenshot(context.Window, _options.ScreenshotPath);
        }

        if (!_hudState.IsCapturingText && input.ZoomMultiplier.HasValue)
        {
            _cameraRig.AdjustZoom(input.ZoomMultiplier.Value);
        }

        if (_options.AutoAttackSeconds > 0f)
        {
            _autoAttack.Update((float)dt, _options.AutoAttackSeconds, _session, _session);
        }

        Vector2 move = _hudState.IsCapturingText
            ? Vector2.Zero
            : (_options.AutoWalk is (float awx, float awy) ? new Vector2(awx, awy) : input.MoveDirection);
        if (_worldCapture is not null)
        {
            move = _worldCapture.SteerMovement(move, _session.RemoteEntities, _session.LocalPlayerInterpolatedPosition);
        }
        _sinceLastSpacePress = MathF.Min(999f, _sinceLastSpacePress + (float)dt);
        bool canJumpInput = !_hudState.IsCapturingText && !_hudState.HasActiveModal;
        bool sprint = !_hudState.IsCapturingText && input.Sprint;
        bool jump = (canJumpInput && input.JumpPressed) ||
            string.Equals(_options.UiPreview, "jump", StringComparison.OrdinalIgnoreCase);
        if (canJumpInput && input.JumpPressed && _session.IsLocalPlayerCreative)
        {
            if (_sinceLastSpacePress <= 0.32f)
            {
                bool nextFlight = !_session.IsLocalPlayerCreativeFlying;
                _ = _session.TrySetCreativeFlight(nextFlight);
                _hudRenderer?.PushNotification(
                    GameText.Get(nextFlight ? "creative.flight_enabled" : "creative.flight_disabled"),
                    NoticeTone.Info);
                _sinceLastSpacePress = 999f;
                jump = false;
            }
            else
            {
                _sinceLastSpacePress = 0f;
            }
        }

        if (_session.IsLocalPlayerCreativeFlying)
        {
            jump = false;
        }

        _session.Update(dt, move, sprint, jump);

        this.FlushSessionFeeds();

        Vector2 playerPos = _session.LocalPlayerInterpolatedPosition;
        float tileSize = _session.ChunkWorld.TileSize;
        int ptx = (int)MathF.Floor(playerPos.X / tileSize);
        int pty = (int)MathF.Floor(playerPos.Y / tileSize);

        _telemetry.Update(context.Window, _session, _session, _worldRenderer.VectorArt, ptx, pty, (cx, cy) => _worldRenderer?.EvictDistant(cx, cy, 7));
        _hudRenderer?.UpdateExploration(_session, (float)dt, _options.CaptureFrames > 0 || _options.AutoExit ? int.MaxValue : 4);

        bool inside = _worldRenderer.TryGetBuildingAt(playerPos, out RectangleF room);
        float rateDt = _options.CaptureFrames > 0 ? 1f / 15f : (float)dt;
        _cameraRig.Update(playerPos, inside, in room, rateDt);
        if (_sound is not null)
        {
            WorldSoundFrame soundFrame = _soundProbe.Read(_session, _hudState, _camera.Position, move, sprint, _worldRenderer.NightFactor > 0.5f, _worldRenderer.RainIntensity);
            _sound.Update(in soundFrame, _session.RemoteEntities, (float)dt);
        }
    }

    /// <inheritdoc/>
    public override void Render(SceneContext context, SpriteBatch spriteBatch, double dt)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(spriteBatch);

        if (_pendingLogoutTask is not null || _cameraRig is null || _worldRenderer is null || _hudRenderer is null || !_session.IsReady)
        {
            return;
        }

        float frameDt = _options.CaptureFrames > 0 ? 1f / 15f : (float)dt;
        _worldRenderer.EnsureWorldBound(_session);
        _worldRenderer.Feel = new ImpactFeelOptions(_hudRenderer.Settings.ScreenShake, _hudRenderer.Settings.ReduceFlashes);
        _worldRenderer.QualityChoice = _hudRenderer.Settings.GraphicsQuality; // cosmetic only (ADR-041)
        _worldRenderer.PixelArtMode = _hudRenderer.Settings.PixelArtMode; // cosmetic only (ADR-051)
        _worldRenderer.PixelScaleChoice = _hudRenderer.Settings.PixelScaleChoice;
        _worldRenderer.DuelRing = _hudState.Duel is { Phase: DuelPhase.Countdown or DuelPhase.Fighting } ring ? (ring.Center, ring.Radius) : null;
        _worldRenderer.WarFlags = _hudState.GuildWar is { OnField: true } war ? (war.Arena, war.CentreFlag, war.NorthFlag, war.SouthFlag) : null;
        _worldRenderer.Render(
            _session,
            _cameraRig,
            context.WindowWidth,
            context.WindowHeight,
            frameDt,
            _options.TimeScale,
            spriteBatch,
            _hudRenderer.Font,
            _mouseWorldPosition,
            _hudRenderer.Settings.ShowCombatNumbers,
            _hudState.BuildPalette,
            _hudRenderer.WorldFontSet,
            _hudRenderer.Settings.ShowRealmTitles);
        _hudRenderer.Settings.EffectiveGraphicsQuality = _worldRenderer.Quality;

        // No prompt while dead: Update stops refreshing the target then (ADR-031 death screen).
        _hudState.InteractPrompt = _session.LocalDeath is null ? _interaction.BuildPrompt(_worldToScreen) : null;
        Vector2 playerScreen = _worldToScreen(_session.LocalPlayerInterpolatedPosition - new Vector2(0f, _session.LocalPlayerJumpHeight));
        _hudRenderer.Update(_session, context.WindowWidth, context.WindowHeight, frameDt, _mouseScreenPosition, _worldRenderer.FeedbackTracker, _mouseWorldPosition);
        if (_hudRenderer.LinkState == SessionLinkState.SignedOut && !_signedOutMenuOpened)
        {
            // The server refused the reconnect sign-in: the session cannot recover, so offer Back to Title Screen at once.
            _signedOutMenuOpened = true;
            _hudRenderer.OpenSettings(SettingsPage.Menu);
        }

        _hudRenderer.Render(
            _session,
            spriteBatch,
            context.WindowWidth,
            context.WindowHeight,
            frameDt,
            _mouseScreenPosition,
            _worldRenderer.FeedbackTracker,
            playerScreen,
            _worldRenderer.TimeOfDayHour,
            _worldRenderer.NightFactor,
            _worldRenderer.RainIntensity);
        this.PlayLuckyWheelAudioCues();

        base.Render(context, spriteBatch, dt);

        _frameCount++;
        if (_worldCapture is not null)
        {
            bool interactionsWaiting =
                _trade?.IsCaptureWaiting(_frameCount) == true || _repair?.IsCaptureWaiting(_frameCount) == true ||
                _furnace?.IsCaptureWaiting(_frameCount) == true || _playerTrade?.IsCaptureWaiting(_frameCount) == true ||
                _duels?.IsCaptureWaiting(_frameCount) == true || _guildWars?.IsCaptureWaiting(_frameCount) == true ||
                _party?.IsCaptureWaiting(_frameCount) == true || _riftAutomation?.IsCaptureWaiting(_frameCount) == true ||
                _mail?.IsCaptureWaiting(_frameCount) == true;
            _worldCapture.AfterFrame(
                context,
                _frameCount,
                interactionsWaiting,
                _session.RemoteEntities,
                _session.LocalWater,
                _worldToScreen,
                _session.LocalDeath is not null);
        }

#if DEBUG
        GLEnum glError = context.Device.Gl.GetError();
        if (glError != GLEnum.NoError)
        {
            Console.WriteLine($"[OpenGL Error] {glError}");
        }
#endif
    }

    /// <inheritdoc/>
    public override void Resize(SceneContext context, int width, int height)
    {
        ArgumentNullException.ThrowIfNull(context);
        base.Resize(context, width, height);
        _cameraRig?.Resize(width, height);
    }

    /// <summary>
    /// Opens the forge enhancement window (ADR-024). This is the one entry point for every forge context: the
    /// <c>U</c> key, interacting at a placed Forge Anvil, and clicking any NPC whose spec has
    /// <see cref="NpcCapabilities.ForgeArtisan"/> (the sanctuary or a village blacksmith). The server accepts the enhance
    /// command near the same stations (<c>InventoryService.IsNearForgeStation</c>).
    /// </summary>
    /// <returns><see langword="true"/> when the window is open; <see langword="false"/> when no forge station is in reach.</returns>
    public bool OpenForgeWindow()
    {
        if (_hudRenderer is null)
        {
            return false;
        }

        if (!_session.IsNearForgeStation())
        {
            _hudRenderer.PushNotification(GameText.Get("forge.need_station"), NoticeTone.Warning);
            return false;
        }

        _hudState.CloseAllModals();
        _inventoryInput.ResetDragState();
        _hudState.ShowForgeModal = true;
        return true;
    }

    /// <inheritdoc/>
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _inventoryInput.AttachHud(null);
            _hudRenderer?.Dispose();
            _hudRenderer = null;
            _worldRenderer?.Dispose();
            _worldRenderer = null;
        }

        base.Dispose(disposing);
    }

    private void PollPendingLogout(SceneContext context)
    {
        if (_pendingLogoutTask is null || !_pendingLogoutTask.IsCompleted)
        {
            return;
        }

        Task completed = _pendingLogoutTask;
        _pendingLogoutTask = null;
        try
        {
            completed.GetAwaiter().GetResult();
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // Proceed cleanly back to the start screen.
        }

        StartScene? next = null;
        try
        {
            next = new StartScene(_flow);
            context.Scenes.ChangeScene(next, transitionDuration: 0.16f);
            next = null;
        }
        finally
        {
            next?.Dispose();
        }
    }

    private void FlushSessionFeeds()
    {
        _dirtyChunksScratch.Clear();
        _session.DrainDirtyChunks(_dirtyChunksScratch);
        for (int i = 0; i < _dirtyChunksScratch.Count; i++)
        {
            (int cx, int cy) = _dirtyChunksScratch[i];
            _worldRenderer!.InvalidateChunk(cx, cy);
            _hudRenderer!.InvalidateMinimapChunk(cx, cy);
        }

        _notificationsScratch.Clear();
        _session.DrainHudNotifications(_notificationsScratch);
        for (int i = 0; i < _notificationsScratch.Count; i++)
        {
            _hudRenderer!.PushNotification(_notificationsScratch[i].Text, _notificationsScratch[i].Tone);
            _sound?.OnNotification();
        }
    }

    private void ApplyZoomPreset(int preset)
    {
        if (_cameraRig is null)
        {
            return;
        }

        float zoom = preset switch
        {
            0 => 1.55f,
            2 => 2.40f,
            _ => 1.95f,
        };
        _cameraRig.SetZoom(zoom);
    }

    /// <summary>
    /// Opens the forge window and freezes its animation on one outcome for screenshot review (<c>CARBON_FORGE_PREVIEW</c>).
    /// Visual only: no request is sent, so it cannot change any item.
    /// </summary>
    private void StartForgePreview(string spec)
    {
        _forgePreviewStarted = true;
        string[] parts = spec.Split(':', 2, StringSplitOptions.TrimEntries);
        EnhancementOutcome outcome = parts[0].ToUpperInvariant() switch
        {
            "SUCCESS" => EnhancementOutcome.Success,
            "NOCHANGE" => EnhancementOutcome.NoChange,
            "DOWNGRADE" => EnhancementOutcome.Downgrade,
            "DESTROYED" => EnhancementOutcome.Destroyed,
            _ => EnhancementOutcome.None,
        };
        float seconds = 0f;
        bool frozen = parts.Length == 2 && float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out seconds);
        _hudState.ShowForgeModal = true;
        _hudRenderer!.ForgeVfx.Preview(outcome, seconds, frozen);
        Console.WriteLine($"[ForgePreview] {outcome} {(frozen ? $"frozen at {seconds.ToString(CultureInfo.InvariantCulture)} s" : "playing")}");
    }

    private void ToggleForgeStationModal()
    {
        if (_hudRenderer is not null && _hudState.ShowForgeModal)
        {
            _hudState.ShowForgeModal = false;
            return;
        }

        _ = this.OpenForgeWindow();
    }

    /// <summary>Gets whether an NPC archetype trades (the village and sanctuary traders, ADR-025).</summary>
    private bool IsTraderNpc(in RemoteEntityView entity) =>
        entity.Kind == EntityKind.Npc && (_session.GetNpcCapabilities(entity.ArchetypeId) & NpcCapabilities.Trader) != 0;

    private void OnCharacterReceived(char ch)
    {
        if (_hudState.IsSocialInputCapturingText)
        {
            _ = _hudRenderer?.SocialWindow.AppendSocialChar(ch);
        }
        else if (_hudState.IsMailInputCapturingText)
        {
            _mail?.TypeChar(ch);
        }
        else if (_hudState.IsAuctionInputCapturingText)
        {
            _auction?.TypeChar(ch);
        }
        else if (_hudState.IsCreativeSearchCapturingText)
        {
            _ = _hudRenderer?.InventoryTab.AppendCreativeSearchChar(ch);
        }
        else if (_hudState.IsWorldMapInputCapturingText)
        {
            _ = _hudRenderer?.WorldMapWindow.AppendWorldMapPinChar(ch);
        }
        else if (_hudState.Chat.IsTyping)
        {
            _ = _hudState.Chat.AppendChar(ch);
        }
        else if (ch == '/' && !_hudState.HasActiveModal && _session.LocalDeath is null)
        {
            _hudState.Chat.BeginCommandTyping();
        }
    }

    /// <summary>
    /// Chat input (ADR-058): drains pushed lines, Enter opens the input line and sends it, Backspace deletes (held: repeats),
    /// and clicks on the panel (tabs, names, offers) are used before the world sees them. The Social panel and the social
    /// buttons under a player target (ADR-060) take their clicks first.
    /// </summary>
    /// <returns><see langword="true"/> when the chat panel used this frame's left click.</returns>
    private bool RouteChatInput(in DesktopInputFrame input, int windowWidth, int windowHeight, float dt)
    {
        ChatPanelState chat = _hudState.Chat;
        _hudRenderer!.UpdateChat(_session.Chat, dt, input.MouseScreenPosition, windowWidth, windowHeight, _session, _hudState.IsSingleplayer ? null : _session.Social);
        if (!_hudState.IsSingleplayer)
        {
            _hudRenderer.UpdateSocial(
                _session.Social,
                _session.ActiveCharacterName,
                dt,
                input.MouseScreenPosition,
                windowWidth,
                windowHeight,
                _session.Chat,
                _session.LocalPlayerGold);
        }

        bool usedClick = input.LeftClickPressed &&
            _hudRenderer.ChatPanel.HandleChatClick(_session.Chat, input.MouseScreenPosition, windowWidth, windowHeight, _hudState.IsSingleplayer ? null : _session.Social, _hudState.IsSingleplayer ? null : _session.PlayerTrade);
        if (chat.IsTyping)
        {
            _hudRenderer.HandleChatTypingKeys(_session.Chat, input.ChatUpPressed, input.ChatDownPressed, input.ChatTabPressed, input.ShiftHeld);
            if (input.ConfirmPressed)
            {
                _hudRenderer.SubmitChat(_session.Chat, _session.LocalPlayerDiamonds, _hudState.IsSingleplayer ? null : _session.Social, _hudState.IsSingleplayer || _duels is null ? null : _duels.InviteByName, _hudState.IsSingleplayer || _guildWars is null ? null : _guildWars.Challenge, _hudState.IsSingleplayer || _party is null ? null : _party.Send);
            }
            else if (input.BackspacePressed)
            {
                _chatBackspaceHeld = 0f;
                _ = chat.Backspace();
            }
            else if (input.BackspaceDown)
            {
                _chatBackspaceHeld += dt;
                if (_chatBackspaceHeld >= 0.36f)
                {
                    _chatBackspaceHeld -= 0.055f;
                    _ = chat.Backspace();
                }
            }
        }

        return usedClick;
    }

    private void PlayLuckyWheelAudioCues()
    {
        if (_hudRenderer is null)
        {
            return;
        }

        _hudRenderer.LuckyWheelWindow.ConsumeLuckyWheelAudio(
            out bool pegTick,
            out bool spinStarted,
            out bool spinLanded,
            out bool jackpotLanded,
            out bool spinRefused);
        if (spinStarted)
        {
            _flow.Audio?.Play(AudioCueIds.EnchantRoll);
        }

        if (pegTick)
        {
            _flow.Audio?.Play(AudioCueIds.UiHover);
        }

        if (spinLanded)
        {
            _flow.Audio?.Play(jackpotLanded ? AudioCueIds.ForgeSuccess : AudioCueIds.EnchantSuccess);
        }

        if (spinRefused)
        {
            _flow.Audio?.Play(AudioCueIds.UiError);
        }
    }

    private static bool IsWithinNpcReach(IWorldSession session, ulong npcNetworkId, float maxDistance)
    {
        if (npcNetworkId == 0UL)
        {
            return false;
        }

        Vector2 playerPos = session.LocalPlayerInterpolatedPosition;
        float maxDistSq = maxDistance * maxDistance;
        IReadOnlyList<RemoteEntityView> remotes = session.RemoteEntities;
        for (int i = 0; i < remotes.Count; i++)
        {
            RemoteEntityView remote = remotes[i];
            if (remote.NetworkId == npcNetworkId && remote.Kind == EntityKind.Npc)
            {
                return Vector2.DistanceSquared(playerPos, remote.Position) <= maxDistSq;
            }
        }

        return false;
    }

    private static void CaptureManualScreenshot(IGameWindow window, string filePath)
    {
        try
        {
            ScreenshotCapture.Capture(window.Device.Gl, window.Width, window.Height, filePath);
            Console.WriteLine($"[Screenshot] Saved capture to: {filePath}");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            Console.WriteLine($"[Screenshot Error] {ex.Message}");
        }
    }

    // A click on the hunt's card must not also swing at the world behind it.
    private bool HandleTreasureClick(in DesktopInputFrame input, int width, int height)
    {
        if (!input.LeftClickPressed || _hudRenderer is null || _session is null || _hudState.IsSingleplayer)
        {
            return false;
        }

        UiScaleState ui = _hudRenderer.UiScale;
        ui.Resize(width, height);
        return _treasure.HandleClick(
            ui.ToCanvas(input.MouseScreenPosition),
            ui.CanvasWidth,
            _hudRenderer.GetTreasureTrackerTop(ui.CanvasWidth),
            _session.LocalTreasure,
            _hudState.FrameTime,
            _session.TryDigTreasure,
            _session.TryGiveUpTreasure);
    }
}
