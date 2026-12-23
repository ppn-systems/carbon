// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Hud.Quests;
using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Social;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.PlayerTrade;
using Carbon.Desktop.Abstractions.World.Smelting;
using Carbon.Desktop.Abstractions.World.Storage;
using Carbon.Desktop.Abstractions.World.Trading;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.Hud.Auction;
using Carbon.Desktop.Hud.Mail;
using Carbon.Desktop.Hud.Bounties;
using Carbon.Desktop.Hud.Character;
using Carbon.Desktop.Hud.Codex;
using Carbon.Desktop.Hud.Crafting;
using Carbon.Desktop.Hud.Inventory;
using Carbon.Desktop.Hud.LuckyWheel;
using Carbon.Desktop.Hud.Pets;
using Carbon.Desktop.Hud.Rift;
using Carbon.Desktop.Hud.Tower;
using Carbon.Desktop.Hud.Minimap;
using Carbon.Desktop.Hud.PlayerTrade;
using Carbon.Desktop.Hud.Repair;
using Carbon.Desktop.Hud.Smelting;
using Carbon.Desktop.Hud.Social;
using Carbon.Desktop.Hud.Storage;
using Carbon.Desktop.Hud.Trade;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Auction;
using Carbon.Desktop.Abstractions.Mail;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Hud.Settings;
using Carbon.Desktop.Hud.Minimap.WorldMap;
using Carbon.Desktop.Ui.Menu.Widgets;

namespace Carbon.Desktop.Hud;

/// <summary>
/// Centralizes active modal 3-pass rendering and modal hit-testing so <see cref="HudOverlayRenderer"/>
/// does not duplicate modal switch-statements across input and render paths.
/// </summary>
internal sealed class HudModalDispatcher(
    SettingsModalWidget settingsModal,
    InventoryModalWidget bagModal,
    CharacterSheetModalWidget characterModal,
    CraftingModalWidget craftModal,
    ClassSkillsModalWidget skillsModal,
    ForgeAnvilModalWidget forgeModal,
    RepairModalWidget repairWidget,
    WorldMapModalWidget worldMap,
    SocialModalWidget socialModal)
{
    // Close-button priority, highest first. Settings and the player window close through their own chrome.
    private static readonly HudModalKind[] s_closePriority =
    [
        HudModalKind.Forge, HudModalKind.SkillMaster, HudModalKind.LuckyWheel, HudModalKind.Tower, HudModalKind.Festival, HudModalKind.Quests, HudModalKind.Rift, HudModalKind.Trade, HudModalKind.Repair, HudModalKind.Furnace, HudModalKind.Chest, HudModalKind.GuildVault, HudModalKind.Auction, HudModalKind.Mail, HudModalKind.BountyBoard, HudModalKind.Codex, HudModalKind.Pets, HudModalKind.PlayerTrade, HudModalKind.Social, HudModalKind.WorldMap, HudModalKind.Player,
    ];

    // Contains-point priority, highest first.
    private static readonly HudModalKind[] s_containsPriority =
    [
        HudModalKind.WorldMap, HudModalKind.Settings, HudModalKind.Player, HudModalKind.SkillMaster, HudModalKind.LuckyWheel, HudModalKind.Tower, HudModalKind.Festival, HudModalKind.Quests, HudModalKind.Rift, HudModalKind.Forge,
        HudModalKind.Trade, HudModalKind.Repair, HudModalKind.Furnace, HudModalKind.Chest, HudModalKind.GuildVault, HudModalKind.Auction, HudModalKind.Mail, HudModalKind.BountyBoard, HudModalKind.Codex, HudModalKind.Pets, HudModalKind.PlayerTrade, HudModalKind.Social,
    ];

    private readonly PlayerTradeModalWidget _playerTradeWidget = new();
    private readonly AuctionTooltip _auctionTooltip = new();
    private readonly MailTooltip _mailTooltip = new();
    private readonly BountyBoardModalWidget _bountyModal = new();
    private readonly CodexModalWidget _codexModal = new();
    private readonly SkillMasterModalWidget _skillMasterModal = new();
    private readonly LuckyWheelModalWidget _luckyWheelModal = new();
    private readonly PetWindowWidget _petWindow = new();
    private readonly TowerModalWidget _towerModal = new();
    private readonly QuestModalWidget _questModal = new();
    private readonly Festivals.FestivalShopWidget _festivalShop = new();
    private readonly RiftModalWidget _riftModal = new();

    internal CodexModalWidget CodexModal => _codexModal;

    internal PetWindowWidget PetWindow => _petWindow;

    internal SkillMasterModalWidget SkillMasterModal => _skillMasterModal;

    internal LuckyWheelModalWidget LuckyWheelModal => _luckyWheelModal;

    public bool TryHitTestCloseButton(HudUiState state, Vector2 mousePos, int viewportWidth, int viewportHeight)
    {
        switch (state.FirstOpen(s_closePriority))
        {
            case HudModalKind.Forge:
                return forgeModal.TryHitTestCloseButton(mousePos, viewportWidth, viewportHeight);
            case HudModalKind.Trade:
                return TradeModalWidget.TryHitTestCloseButton(mousePos, viewportWidth, viewportHeight);
            case HudModalKind.Repair:
                {
                    (float ox, float oy) = RepairLayout.Origin(viewportWidth, viewportHeight);
                    return RepairLayout.CloseRect(ox, oy).Contains(mousePos);
                }

            case HudModalKind.Furnace:
                {
                    (float ox, float oy) = FurnaceLayout.Origin(viewportWidth, viewportHeight);
                    return FurnaceLayout.CloseRect(ox, oy).Contains(mousePos);
                }

            case HudModalKind.Chest:
                {
                    int capacity = (state.DisplayedChest ?? state.Chest)?.Capacity ?? ChestLayout.SingleChestSlots;
                    (float ox, float oy) = ChestLayout.Origin(viewportWidth, viewportHeight, capacity);
                    return ChestLayout.CloseRect(ox, oy).Contains(mousePos);
                }

            case HudModalKind.GuildVault:
                {
                    (float ox, float oy) = GuildVaultLayout.Origin(viewportWidth, viewportHeight);
                    return GuildVaultLayout.CloseRect(ox, oy).Contains(mousePos);
                }

            case HudModalKind.Auction:
                {
                    (float ox, float oy) = AuctionLayout.Origin(viewportWidth, viewportHeight);
                    return AuctionLayout.CloseRect(ox, oy).Contains(mousePos);
                }

            case HudModalKind.Mail:
                {
                    (float ox, float oy) = MailLayout.Origin(viewportWidth, viewportHeight);
                    return MailLayout.CloseRect(ox, oy).Contains(mousePos);
                }

            case HudModalKind.PlayerTrade:
                {
                    (float ox, float oy) = PlayerTradeLayout.Origin(viewportWidth, viewportHeight);
                    return PlayerTradeLayout.CloseRect(ox, oy).Contains(mousePos);
                }

            case HudModalKind.WorldMap:
                return WorldMapModalWidget.TryHitTestCloseButton(mousePos, viewportWidth, viewportHeight);
            case HudModalKind.Social:
                return SocialModalLayout.TryHitTestClose(mousePos, viewportWidth, viewportHeight);
            case HudModalKind.BountyBoard:
                {
                    (float ox, float oy) = BountyBoardLayout.Origin(viewportWidth, viewportHeight);
                    return BountyBoardLayout.CloseRect(ox, oy).Contains(mousePos);
                }
            case HudModalKind.Codex:
                return CodexModalLayout.HitClose(mousePos, viewportWidth, viewportHeight);
            case HudModalKind.Pets:
                return PetWindowLayout.Close(viewportWidth, viewportHeight).Contains(mousePos);
            case HudModalKind.SkillMaster:
                return SkillMasterModalWidget.TryHitTestCloseButton(mousePos, viewportWidth, viewportHeight);
            case HudModalKind.LuckyWheel:
                return LuckyWheelModalWidget.TryHitTestCloseButton(mousePos, viewportWidth, viewportHeight);
            case HudModalKind.Tower:
                {
                    Graphics.Batching.Common.RectangleF panel = TowerWindowLayout.Panel(viewportWidth, viewportHeight);
                    return TowerWindowLayout.Close(in panel).Contains(mousePos);
                }
            case HudModalKind.Quests:
                {
                    Graphics.Batching.Common.RectangleF panel = QuestWindowLayout.Panel(viewportWidth, viewportHeight);
                    return QuestWindowLayout.Close(in panel).Contains(mousePos);
                }
            case HudModalKind.Festival:
                {
                    Graphics.Batching.Common.RectangleF panel = Festivals.FestivalWindowLayout.Panel(viewportWidth, viewportHeight);
                    return Festivals.FestivalWindowLayout.Close(in panel).Contains(mousePos);
                }
            case HudModalKind.Rift:
                {
                    Graphics.Batching.Common.RectangleF panel = RiftWindowLayout.Panel(viewportWidth, viewportHeight);
                    return RiftWindowLayout.Close(in panel).Contains(mousePos);
                }
            case HudModalKind.Player:
                return state.ActivePlayerTab switch
                {
                    PlayerModalTab.Inventory => bagModal.TryHitTestCloseButton(mousePos, viewportWidth, viewportHeight),
                    PlayerModalTab.Crafting => CraftingModalWidget.TryHitTestCloseButton(mousePos, viewportWidth, viewportHeight),
                    PlayerModalTab.Character => CharacterSheetModalWidget.TryHitTestCloseButton(mousePos, viewportWidth, viewportHeight),
                    PlayerModalTab.Skills => ClassSkillsModalWidget.TryHitTestCloseButton(mousePos, viewportWidth, viewportHeight),
                    _ => false,
                };
            case HudModalKind.None:
            case HudModalKind.Settings:
            default:
                return false;
        }
    }

    public bool IsPointInActiveModal(HudUiState state, Vector2 mousePos, int viewportWidth, int viewportHeight) =>
        state.FirstOpen(s_containsPriority) switch
        {
            HudModalKind.WorldMap => WorldMapModalWidget.ContainsPoint(mousePos, viewportWidth, viewportHeight),
            HudModalKind.Settings => settingsModal.ContainsPoint(mousePos, viewportWidth, viewportHeight, state.IsSingleplayer),
            HudModalKind.Player => state.ActivePlayerTab switch
            {
                PlayerModalTab.Inventory => bagModal.ContainsPoint(mousePos, viewportWidth, viewportHeight),
                PlayerModalTab.Character => characterModal.ContainsPoint(mousePos, viewportWidth, viewportHeight),
                PlayerModalTab.Crafting => craftModal.ContainsPoint(mousePos, viewportWidth, viewportHeight),
                PlayerModalTab.Skills => skillsModal.ContainsPoint(mousePos, viewportWidth, viewportHeight),
                _ => false,
            },
            HudModalKind.Forge => forgeModal.ContainsPoint(mousePos, viewportWidth, viewportHeight),
            HudModalKind.Trade => TradeModalWidget.ContainsPoint(mousePos, viewportWidth, viewportHeight),
            HudModalKind.Repair => RepairModalWidget.ContainsPoint(mousePos, viewportWidth, viewportHeight),
            HudModalKind.Furnace => FurnaceLayout.Contains(mousePos, viewportWidth, viewportHeight),
            HudModalKind.Chest => ChestLayout.Contains(mousePos, viewportWidth, viewportHeight, (state.DisplayedChest ?? state.Chest)?.Capacity ?? ChestLayout.SingleChestSlots),
            HudModalKind.GuildVault => GuildVaultLayout.Contains(mousePos, viewportWidth, viewportHeight),
            HudModalKind.Auction => AuctionLayout.Contains(mousePos, viewportWidth, viewportHeight),
            HudModalKind.Mail => MailLayout.Contains(mousePos, viewportWidth, viewportHeight),
            HudModalKind.PlayerTrade => PlayerTradeLayout.Contains(mousePos, viewportWidth, viewportHeight),
            HudModalKind.Social => SocialModalLayout.ContainsPoint(mousePos, viewportWidth, viewportHeight),
            HudModalKind.BountyBoard => BountyBoardLayout.Contains(mousePos, viewportWidth, viewportHeight),
            HudModalKind.Codex => CodexModalLayout.Contains(mousePos, viewportWidth, viewportHeight),
            HudModalKind.Pets => PetWindowLayout.Contains(mousePos, viewportWidth, viewportHeight),
            HudModalKind.SkillMaster => SkillMasterModalWidget.ContainsPoint(mousePos, viewportWidth, viewportHeight),
            HudModalKind.LuckyWheel => LuckyWheelModalWidget.ContainsPoint(mousePos, viewportWidth, viewportHeight),
            HudModalKind.Rift => RiftWindowLayout.Contains(mousePos, viewportWidth, viewportHeight),
            HudModalKind.Tower => TowerWindowLayout.Contains(mousePos, viewportWidth, viewportHeight),
            HudModalKind.Quests => QuestWindowLayout.Contains(mousePos, viewportWidth, viewportHeight),
            HudModalKind.Festival => Festivals.FestivalWindowLayout.Contains(mousePos, viewportWidth, viewportHeight),
            HudModalKind.None or _ => false,
        };

    /// <summary>
    /// Draws the modal being shown: the open one, or the last one while its close animation plays. The scrim's alpha
    /// follows the transition, so the backdrop dims in on open and out on close.
    /// </summary>
    /// <param name="state">The HUD state; supplies the displayed modal kind and its data.</param>
    /// <param name="settings">The client UI settings shown by the settings window.</param>
    /// <param name="world">The world read model the modals draw from.</param>
    /// <param name="art">The vector art store, or null when art is unavailable.</param>
    /// <param name="mapArchive">The explored-map archive for the world map.</param>
    /// <param name="spriteBatch">The sprite batch used for modal text and icons.</param>
    /// <param name="geometryBatch">The geometry batch used for scrims and panel geometry.</param>
    /// <param name="uiSkin">The nine-slice UI skin.</param>
    /// <param name="hudFonts">The HUD font set.</param>
    /// <param name="backdropProj">Unscaled projection for the full-screen scrim, which must cover the viewport at every scale.</param>
    /// <param name="screenProj">Panel projection; the open/close transition scales it about the viewport centre.</param>
    /// <param name="viewportWidth">The window width in pixels.</param>
    /// <param name="viewportHeight">The window height in pixels.</param>
    /// <param name="mouseScreenPos">The mouse position in canvas coordinates, or null when the modal should not react to it.</param>
    /// <param name="animTime">Accumulated animation time in seconds.</param>
    /// <param name="modIconCache">Optional cached <c>pack.png</c> textures for the Mods settings page.</param>
    /// <param name="device">Optional graphics device used to decode <c>pack.png</c> icons lazily.</param>
    public void RenderActiveModal(
        HudUiState state,
        UiSettings settings,
        IWorldReadModel world,
        IVectorArtLibrary? art,
        ExploredMapArchive mapArchive,
        SpriteBatch spriteBatch,
        GeometryBatch geometryBatch,
        NineSliceUiSkin uiSkin,
        GameFontSet hudFonts,
        in Matrix4x4 backdropProj,
        in Matrix4x4 screenProj,
        int viewportWidth,
        int viewportHeight,
        Vector2? mouseScreenPos,
        float animTime,
        ModPackIconCache? modIconCache = null,
        IGraphicsDevice? device = null)
    {
        if (!state.HasActiveModal && !state.ModalTransition.IsVisible)
        {
            return;
        }

        BitmapFont hudFont = hudFonts.Ui;
        switch (state.DisplayedModalKind)
        {
            case HudModalKind.Settings:
                DrawScrim(geometryBatch, in backdropProj, viewportWidth, viewportHeight, Dim(160, state));
                SettingsModalContext modalCtx = new(
                    state.IsSingleplayer,
                    state.LocalCheatsEnabled,
                    state.LocalCheatsUsed,
                    world.IsLocalPlayerCreative ? Contracts.Common.GameMode.Creative : Contracts.Common.GameMode.Survival,
                    InWorld: true);
                spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
                settingsModal.DrawSkin(spriteBatch, uiSkin, settings, viewportWidth, viewportHeight, mouseScreenPos, modalCtx, modIconCache, device);
                spriteBatch.End();
                if (settingsModal.CurrentPage == SettingsPage.Mods)
                {
                    geometryBatch.Begin(screenProj);
                    settingsModal.DrawGeometry(geometryBatch, hudFont, viewportWidth, viewportHeight, mouseScreenPos, modalCtx, modIconCache, device);
                    geometryBatch.End();
                }

                spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
                settingsModal.DrawText(spriteBatch, hudFont, settings, viewportWidth, viewportHeight, modalCtx);
                spriteBatch.End();
                break;

            case HudModalKind.Player:
                DrawScrim(geometryBatch, in backdropProj, viewportWidth, viewportHeight, Dim(138, state));
                this.RenderPlayerModalTab(state.ActivePlayerTab, world, art, spriteBatch, geometryBatch, uiSkin, hudFonts, in screenProj, viewportWidth, viewportHeight, mouseScreenPos, animTime, settings.EffectiveGraphicsQuality, state.PointerDown);
                break;

            case HudModalKind.Trade:
                if (state.DisplayedTrader is TraderView trader)
                {
                    TradeModalWidget.Render(spriteBatch, geometryBatch, uiSkin, hudFont, art, screenProj, world, world, trader, state.TradeBasket, state.TradeDragSlot, viewportWidth, viewportHeight, mouseScreenPos, state.TradeStockScrollOffset, state.ModalTransition.Alpha, state.PointerDown);
                }

                break;

            case HudModalKind.Furnace:
                if (state.DisplayedFurnace is FurnaceView furnace)
                {
                    FurnaceModalWidget.Render(spriteBatch, geometryBatch, uiSkin, hudFont, art, screenProj, world, furnace, state.FurnaceDragSlot, viewportWidth, viewportHeight, mouseScreenPos, DateTimeOffset.UtcNow, state.ModalTransition.Alpha, state.PointerDown);
                }

                break;

            case HudModalKind.Chest:
                if (state.DisplayedChest is ChestView chest)
                {
                    ChestModalWidget.Render(spriteBatch, geometryBatch, uiSkin, hudFont, art, screenProj, world, chest, state.ChestDragBagSlot, state.ChestDragChestSlot, viewportWidth, viewportHeight, mouseScreenPos, state.ModalTransition.Alpha, state.PointerDown);
                }

                break;

            case HudModalKind.GuildVault:
                if (state.DisplayedGuildVault is GuildVaultContents vault)
                {
                    GuildVaultModalWidget.Render(spriteBatch, geometryBatch, uiSkin, hudFont, art, screenProj, world, vault, state.GuildVaultView, viewportWidth, viewportHeight, mouseScreenPos, state.ModalTransition.Alpha, state.PointerDown);
                }

                break;

            case HudModalKind.Auction:
                DrawScrim(geometryBatch, in backdropProj, viewportWidth, viewportHeight, Dim(138, state));
                if (state.DisplayedAuction is AuctionContents auction)
                {
                    AuctionModalWidget.Render(spriteBatch, geometryBatch, uiSkin, hudFont, art, screenProj, world, auction, state.AuctionView, viewportWidth, viewportHeight, mouseScreenPos, state.PointerDown);
                    _auctionTooltip.Render(spriteBatch, geometryBatch, hudFonts, screenProj, world, auction, state.AuctionView.Tab, viewportWidth, viewportHeight, mouseScreenPos);
                }

                break;

            case HudModalKind.Mail:
                DrawScrim(geometryBatch, in backdropProj, viewportWidth, viewportHeight, Dim(138, state));
                if (state.DisplayedMail is MailContents mail)
                {
                    MailModalWidget.Render(spriteBatch, geometryBatch, uiSkin, hudFont, art, screenProj, world, mail, state.MailView, viewportWidth, viewportHeight, mouseScreenPos, state.PointerDown);
                    _mailTooltip.Render(spriteBatch, geometryBatch, hudFonts, screenProj, world, mail, state.MailView, viewportWidth, viewportHeight, mouseScreenPos);
                }

                break;

            case HudModalKind.BountyBoard:
                DrawScrim(geometryBatch, in backdropProj, viewportWidth, viewportHeight, Dim(138, state));
                _bountyModal.Render(spriteBatch, geometryBatch, uiSkin, hudFont, screenProj, world, viewportWidth, viewportHeight, mouseScreenPos, state.PointerDown);
                break;

            case HudModalKind.Codex:
                DrawScrim(geometryBatch, in backdropProj, viewportWidth, viewportHeight, Dim(138, state));
                _codexModal.Render(spriteBatch, geometryBatch, uiSkin, hudFont, screenProj, world, art, state.Codex, viewportWidth, viewportHeight, mouseScreenPos, animTime, state.PointerDown);
                break;

            case HudModalKind.Pets:
                DrawScrim(geometryBatch, in backdropProj, viewportWidth, viewportHeight, Dim(138, state));
                _petWindow.Render(spriteBatch, geometryBatch, uiSkin, hudFont, screenProj, world, art, viewportWidth, viewportHeight, mouseScreenPos, animTime, state.PointerDown);
                break;

            case HudModalKind.SkillMaster:
                DrawScrim(geometryBatch, in backdropProj, viewportWidth, viewportHeight, Dim(138, state));
                _skillMasterModal.Render(spriteBatch, geometryBatch, uiSkin, hudFont, in screenProj, world, viewportWidth, viewportHeight, mouseScreenPos, state.PointerDown);
                break;

            case HudModalKind.LuckyWheel:
                DrawScrim(geometryBatch, in backdropProj, viewportWidth, viewportHeight, Dim(146, state));
                _luckyWheelModal.Render(spriteBatch, geometryBatch, uiSkin, hudFonts, art, in screenProj, world, viewportWidth, viewportHeight, mouseScreenPos, animTime, state.PointerDown);
                break;

            case HudModalKind.Tower:
                DrawScrim(geometryBatch, in backdropProj, viewportWidth, viewportHeight, Dim(138, state));
                _towerModal.Render(spriteBatch, geometryBatch, uiSkin, hudFont, screenProj, world, viewportWidth, viewportHeight, mouseScreenPos, state.PointerDown);
                break;
            case HudModalKind.Rift:
                DrawScrim(geometryBatch, in backdropProj, viewportWidth, viewportHeight, Dim(138, state));
                _riftModal.Render(spriteBatch, geometryBatch, uiSkin, hudFont, screenProj, world, state.RiftTier, viewportWidth, viewportHeight, mouseScreenPos, state.PointerDown);
                break;

            case HudModalKind.Quests:
                DrawScrim(geometryBatch, in backdropProj, viewportWidth, viewportHeight, Dim(138, state));
                _questModal.Render(spriteBatch, geometryBatch, uiSkin, hudFont, screenProj, world, state.QuestNpcNetworkId, viewportWidth, viewportHeight, mouseScreenPos, state.PointerDown);
                break;

            case HudModalKind.Festival:
                DrawScrim(geometryBatch, in backdropProj, viewportWidth, viewportHeight, Dim(138, state));
                _festivalShop.Render(spriteBatch, geometryBatch, uiSkin, hudFont, art, screenProj, world, viewportWidth, viewportHeight, mouseScreenPos, state.PointerDown);
                break;

            case HudModalKind.PlayerTrade:
                if (state.DisplayedPlayerTrade is PlayerTradeView playerTrade)
                {
                    _playerTradeWidget.Render(spriteBatch, geometryBatch, uiSkin, hudFonts, art, screenProj, world, playerTrade, viewportWidth, viewportHeight, mouseScreenPos, state.FrameTime, state.ModalTransition.Alpha, state.PointerDown);
                }

                break;

            case HudModalKind.Repair:
                if (state.DisplayedRepair is { IsOpen: true } repairView)
                {
                    repairWidget.Render(spriteBatch, geometryBatch, uiSkin, hudFont, art, screenProj, world, world, repairView, viewportWidth, viewportHeight, mouseScreenPos, state.ModalTransition.Alpha, state.PointerDown);
                }

                break;

            case HudModalKind.Forge:
                DrawScrim(geometryBatch, in backdropProj, viewportWidth, viewportHeight, Dim(138, state));

                spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
                forgeModal.DrawSkin(spriteBatch, uiSkin, world, world, viewportWidth, viewportHeight, mouseScreenPos, state.PointerDown);
                spriteBatch.End();

                geometryBatch.Begin(screenProj);
                forgeModal.DrawGeometry(geometryBatch, world, art, viewportWidth, viewportHeight, animTime, settings.EffectiveGraphicsQuality, world.LocalPlayerGold);
                geometryBatch.End();

                spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
                forgeModal.DrawText(spriteBatch, hudFont, world, world, viewportWidth, viewportHeight, mouseScreenPos, state.PointerDown);
                spriteBatch.End();
                break;

            case HudModalKind.WorldMap:
                Vector2 modalMouse = mouseScreenPos ?? new Vector2(-1f, -1f);
                worldMap.DrawSkin(spriteBatch, geometryBatch, screenProj, uiSkin, world, mapArchive, state.WorldMap, viewportWidth, viewportHeight, modalMouse, state.ModalTransition.Alpha, state.PointerDown);

                geometryBatch.Begin(screenProj);
                worldMap.DrawGeometry(geometryBatch, world, mapArchive, state.WorldMap, viewportWidth, viewportHeight, animTime);
                geometryBatch.End();

                spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
                worldMap.DrawText(spriteBatch, hudFonts, world, mapArchive, state.WorldMap, art, viewportWidth, viewportHeight);
                spriteBatch.End();
                break;

            case HudModalKind.Social:
                if (!state.IsSingleplayer)
                {
                    DrawScrim(geometryBatch, in backdropProj, viewportWidth, viewportHeight, Dim(138, state));

                    spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
                    socialModal.DrawSkin(spriteBatch, uiSkin, viewportWidth, viewportHeight, mouseScreenPos, state.Chat, world.LocalPlayerGold, state.PointerDown);
                    spriteBatch.End();

                    geometryBatch.Begin(screenProj);
                    socialModal.DrawGeometry(geometryBatch, hudFonts, viewportWidth, viewportHeight, state.Chat);
                    geometryBatch.End();

                    spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
                    socialModal.DrawText(spriteBatch, hudFonts, viewportWidth, viewportHeight, state.Chat, world.LocalPlayerGold);
                    spriteBatch.End();

                    if (state.Social.HasConfirmDialog)
                    {
                        geometryBatch.Begin(screenProj);
                        socialModal.DrawTopOverlayGeometry(geometryBatch, viewportWidth, viewportHeight, mouseScreenPos, state.PointerDown);
                        geometryBatch.End();

                        spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
                        socialModal.DrawTopOverlayText(spriteBatch, hudFonts, viewportWidth, viewportHeight, mouseScreenPos, state.PointerDown);
                        spriteBatch.End();
                    }
                }

                break;

            case HudModalKind.None:
            default:
                break;
        }
    }

    /// <summary>Scales a scrim's base alpha by the transition, so the backdrop dims in on open and out on close.</summary>
    private static byte Dim(byte baseAlpha, HudUiState state) => ModalTransition.ScaleAlpha(baseAlpha, state.ModalTransition.Alpha);

    private void RenderPlayerModalTab(
        PlayerModalTab activeTab,
        IWorldReadModel world,
        IVectorArtLibrary? art,
        SpriteBatch spriteBatch,
        GeometryBatch geometryBatch,
        NineSliceUiSkin uiSkin,
        GameFontSet hudFonts,
        in Matrix4x4 screenProj,
        int viewportWidth,
        int viewportHeight,
        Vector2? mouseScreenPos,
        float animTime,
        GraphicsQuality quality,
        bool pointerDown)
    {
        BitmapFont hudFont = hudFonts.Ui;
        switch (activeTab)
        {
            case PlayerModalTab.Inventory:
                spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
                bagModal.DrawSkin(spriteBatch, uiSkin, world, viewportWidth, viewportHeight, mouseScreenPos);
                spriteBatch.End();

                geometryBatch.Begin(screenProj);
                int hoveredModalSlot = bagModal.DrawGeometry(geometryBatch, world, art, viewportWidth, viewportHeight, mouseScreenPos, animTime, quality, hudFont);
                geometryBatch.End();

                spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
                bagModal.DrawText(spriteBatch, hudFonts, world, viewportWidth, viewportHeight, mouseScreenPos);
                spriteBatch.End();

                geometryBatch.Begin(screenProj);
                bagModal.DrawTopOverlayGeometry(geometryBatch, hudFonts, world, art, viewportWidth, viewportHeight, mouseScreenPos, hoveredModalSlot);
                geometryBatch.End();

                spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
                bagModal.DrawTopOverlayText(spriteBatch, hudFonts, world, viewportWidth, viewportHeight, mouseScreenPos, hoveredModalSlot);
                spriteBatch.End();
                break;

            case PlayerModalTab.Character:
                spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
                characterModal.DrawSkin(spriteBatch, uiSkin, world, viewportWidth, viewportHeight, mouseScreenPos, pointerDown);
                spriteBatch.End();

                geometryBatch.Begin(screenProj);
                characterModal.DrawGeometry(geometryBatch, world, viewportWidth, viewportHeight);
                geometryBatch.End();

                spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
                characterModal.DrawText(spriteBatch, hudFonts, world, viewportWidth, viewportHeight);
                spriteBatch.End();

                characterModal.DrawTopOverlay(spriteBatch, geometryBatch, uiSkin, hudFonts, in screenProj, world, viewportWidth, viewportHeight, mouseScreenPos, pointerDown);
                break;

            case PlayerModalTab.Crafting:
                spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
                craftModal.DrawSkin(spriteBatch, uiSkin, world, viewportWidth, viewportHeight, mouseScreenPos, pointerDown);
                spriteBatch.End();

                geometryBatch.Begin(screenProj);
                craftModal.DrawGeometry(geometryBatch, world, art, viewportWidth, viewportHeight);
                geometryBatch.End();

                spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
                craftModal.DrawText(spriteBatch, hudFont, world, viewportWidth, viewportHeight, mouseScreenPos, pointerDown);
                spriteBatch.End();
                break;

            case PlayerModalTab.Skills:
                spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
                skillsModal.DrawSkin(spriteBatch, uiSkin, world, viewportWidth, viewportHeight, mouseScreenPos, pointerDown);
                spriteBatch.End();

                geometryBatch.Begin(screenProj);
                skillsModal.DrawGeometry(geometryBatch, world, viewportWidth, viewportHeight);
                geometryBatch.End();

                spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
                skillsModal.DrawText(spriteBatch, hudFonts, world, viewportWidth, viewportHeight);
                spriteBatch.End();

                geometryBatch.Begin(screenProj);
                skillsModal.DrawTopOverlayGeometry(geometryBatch, hudFont, world, viewportWidth, viewportHeight, mouseScreenPos);
                geometryBatch.End();

                spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
                skillsModal.DrawTopOverlayText(spriteBatch, hudFonts, world, viewportWidth, viewportHeight, mouseScreenPos);
                spriteBatch.End();
                break;

            default:
                break;
        }
    }

    private static void DrawScrim(GeometryBatch geometryBatch, in Matrix4x4 screenProj, int viewportWidth, int viewportHeight, byte alpha)
    {
        geometryBatch.Begin(screenProj);
        geometryBatch.FillRectangle(new RectangleF(0f, 0f, viewportWidth, viewportHeight), new ColorRgba(4, 6, 12, alpha));
        geometryBatch.End();
    }
}
