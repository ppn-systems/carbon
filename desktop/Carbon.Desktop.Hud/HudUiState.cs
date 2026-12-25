// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Hud.Settings;
using System;
using System.Collections.Generic;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Configuration.Modding.Assets;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.Social;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Construction;
using Carbon.Desktop.Abstractions.World.Duels;
using Carbon.Desktop.Abstractions.World.GuildWars;
using Carbon.Desktop.Abstractions.World.Parties;
using Carbon.Desktop.Abstractions.World.PlayerTrade;
using Carbon.Desktop.Abstractions.World.Smelting;
using Carbon.Desktop.Abstractions.World.Storage;
using Carbon.Desktop.Abstractions.World.Trading;
using Carbon.Desktop.Hud.Character;
using Carbon.Desktop.Hud.Chat;
using Carbon.Desktop.Hud.Codex;
using Carbon.Desktop.Hud.Duels;
using Carbon.Desktop.Hud.Invitations;
using Carbon.Desktop.Hud.Social;
using Carbon.Desktop.Hud.Repair;
using Carbon.Desktop.Abstractions.Auction;
using Carbon.Desktop.Abstractions.Mail;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Hud.Auction;
using Carbon.Desktop.Hud.Mail;
using Carbon.Desktop.Hud.Storage;
using Carbon.Progression.Skills;
using Carbon.Desktop.Hud.Minimap.WorldMap;
using Carbon.Desktop.Hud.Targeting;

namespace Carbon.Desktop.Hud;

/// <summary>
/// Which HUD windows are open and what they show (audit OOP-3): the player window and its tab, the forge, trader, repair and
/// settings windows, the trade basket, the carried inventory slot, the interact prompt and the screenshot death preview.
/// The scene owns it and drives it; <see cref="HudOverlayRenderer"/> only reads it. Needs no GL context.
/// </summary>
public sealed class HudUiState
{
    private readonly List<SkillDefinition> _skillScratch = new(8);

    // The open modals, one bit per HudModalKind (Repair lives on RepairWindowState.IsOpen). Several can be open at once;
    // the dispatch picks the winner by its own priority order.
    private int _openModals;
    private TraderView? _trader;
    private FurnaceView? _furnace;
    private ChestView? _chest;
    private PlayerTradeView? _playerTrade;
    private TraderView? _lastTrader;
    private PlayerTradeView? _lastPlayerTrade;
    private FurnaceView? _lastFurnace;
    private ChestView? _lastChest;
    private GuildVaultContents? _guildVault;
    private GuildVaultContents? _lastGuildVault;
    private AuctionContents? _auction;
    private AuctionContents? _lastAuction;
    private MailContents? _mail;
    private MailContents? _lastMail;
    private readonly RepairWindowState _repairSnapshot = new();

    /// <summary>Initializes a state with every window closed.</summary>
    public HudUiState() => this.TradeBasket = new TradeBasket(this.Marks.IsFavorite);

    /// <summary>Gets or sets the NPC network ID for the open Skill Master training modal (ADR-080).</summary>
    public ulong SkillMasterNpcNetworkId { get; set; }

    /// <summary>Gets or sets whether the Skill Master training modal is open (ADR-080).</summary>
    public bool ShowSkillMasterModal
    {
        get => this.IsOpen(HudModalKind.SkillMaster);
        set => this.SetOpen(HudModalKind.SkillMaster, value);
    }

    /// <summary>Gets or sets the NPC network ID for the open Fortune Teller Lucky Wheel modal (ADR-082).</summary>
    public ulong LuckyWheelNpcNetworkId { get; set; }

    /// <summary>Gets or sets whether the Fortune Teller Lucky Wheel modal is open (ADR-082).</summary>
    public bool ShowLuckyWheelModal
    {
        get => this.IsOpen(HudModalKind.LuckyWheel);
        set => this.SetOpen(HudModalKind.LuckyWheel, value);
    }

    /// <summary>Gets or sets whether the HUD overlay is visible.</summary>
    public bool IsVisible { get; set; } = true;

    /// <summary>Gets or sets whether the active game session runs in offline singleplayer mode (ADR-064), hiding MMO Social &amp; Player Trade UI.</summary>
    public bool IsSingleplayer { get; set; }

    /// <summary>Gets or sets whether slash command cheats are currently enabled on the local singleplayer world (ADR-065).</summary>
    public bool LocalCheatsEnabled { get; set; }

    /// <summary>Gets or sets whether cheats have ever been activated on the active singleplayer world (ADR-065).</summary>
    public bool LocalCheatsUsed { get; set; }

    /// <summary>Gets or sets whether the unified tabbed player window (Inventory/Character/Crafting/Skills) is open.</summary>
    public bool ShowPlayerModal
    {
        get => this.IsOpen(HudModalKind.Player);
        set => this.SetOpen(HudModalKind.Player, value);
    }

    /// <summary>Gets or sets the active tab of the unified player modal window.</summary>
    public PlayerModalTab ActivePlayerTab { get; set; } = PlayerModalTab.Inventory;

    /// <summary>Gets or sets whether closing the Character Details popup returns to Inventory instead of exiting all modals.</summary>
    public bool ReturnToInventoryOnClose { get; set; }

    /// <summary>Gets or sets whether the Blacksmith Forge Anvil modal is open.</summary>
    public bool ShowForgeModal
    {
        get => this.IsOpen(HudModalKind.Forge);
        set => this.SetOpen(HudModalKind.Forge, value);
    }

    /// <summary>Gets or sets whether the System Settings &amp; Controls modal is open.</summary>
    public bool ShowSettingsModal
    {
        get => this.IsOpen(HudModalKind.Settings);
        set => this.SetOpen(HudModalKind.Settings, value);
    }

    /// <summary>Gets the form of the settings' Account page (ADR-127).</summary>
    public SettingsAccountForm AccountForm { get; } = new();

    /// <summary>Gets whether a field of the Account page has the keyboard.</summary>
    public bool IsAccountInputCapturingText => this.ShowSettingsModal && this.AccountForm.IsFocused;

    /// <summary>Gets or sets whether the expanded World Map modal is open.</summary>
    public bool ShowWorldMapModal
    {
        get => this.IsOpen(HudModalKind.WorldMap);
        set => this.SetOpen(HudModalKind.WorldMap, value);
    }

    /// <summary>Gets or sets whether the Daily Bounty Board modal is open (ADR-077).</summary>
    public bool ShowBountyBoardModal
    {
        get => this.IsOpen(HudModalKind.BountyBoard);
        set => this.SetOpen(HudModalKind.BountyBoard, value);
    }

    /// <summary>Gets or sets whether the Codex &amp; Cosmetic Wardrobe modal is open (ADR-079).</summary>
    public bool ShowCodexModal
    {
        get => this.IsOpen(HudModalKind.Codex);
        set => this.SetOpen(HudModalKind.Codex, value);
    }

    /// <summary>Gets or sets whether the pet window is open (ADR-104).</summary>
    public bool ShowPetModal
    {
        get => this.IsOpen(HudModalKind.Pets);
        set => this.SetOpen(HudModalKind.Pets, value);
    }

    /// <summary>Gets the Codex &amp; Cosmetic Wardrobe UI state (ADR-079).</summary>
    public CodexModalState Codex { get; } = new();

    /// <summary>Gets or sets the tile coordinates of the currently inspected Bounty Board.</summary>
    public (int TileX, int TileY) BountyBoardTile { get; set; }

    /// <summary>Gets or sets whether the centered Social hub modal is open (ADR-066).</summary>
    public bool ShowSocialModal
    {
        get => this.Social.IsOpen;
        set
        {
            if (value)
            {
                this.Social.Open(this.Social.ActiveTab);
            }
            else
            {
                this.Social.Close();
            }
        }
    }

    /// <summary>Gets interactive camera, pin tool, and naming state for the expanded World Map modal.</summary>
    public WorldMapUiState WorldMap { get; } = new();

    /// <summary>Gets or sets the open trader window's stock (ADR-025), or <see langword="null"/> when it is closed.</summary>
    public TraderView? Trader
    {
        get => this.IsOpen(HudModalKind.Trade) ? _trader : null;
        set
        {
            _trader = value;
            this.SetOpen(HudModalKind.Trade, value is not null);
        }
    }

    /// <summary>Gets the active character's favourite items and pinned recipes.</summary>
    public CharacterMarks Marks { get; } = new();

    /// <summary>Gets the trade window's staged sell basket and buy cart (ADR-025 D18).</summary>
    public TradeBasket TradeBasket { get; }

    /// <summary>Gets or sets the bag slot being dragged towards the basket, or -1.</summary>
    public int TradeDragSlot { get; set; } = -1;

    /// <summary>Gets or sets the vertical scroll offset (first visible row index) in the trader stock list.</summary>
    public int TradeStockScrollOffset { get; set; }

    /// <summary>Gets the repair window (ADR-028); open while <see cref="RepairWindowState.IsOpen"/>.</summary>
    public RepairWindowState Repair { get; } = new();

    /// <summary>Gets or sets the open furnace window's furnace (ADR-053), or <see langword="null"/>.</summary>
    public FurnaceView? Furnace
    {
        get => this.IsOpen(HudModalKind.Furnace) ? _furnace : null;
        set
        {
            _furnace = value;
            this.SetOpen(HudModalKind.Furnace, value is not null);
        }
    }

    /// <summary>Gets or sets the bag slot being dragged in the furnace window, or -1.</summary>
    public int FurnaceDragSlot { get; set; } = -1;

    /// <summary>Gets the furnace to draw: the open one, or the last one while the window fades out.</summary>
    public FurnaceView? DisplayedFurnace => this.Furnace ?? (this.ModalTransition.IsVisible ? _lastFurnace : null);

    /// <summary>Gets or sets the open chest window's chest (ADR-072), or <see langword="null"/>.</summary>
    public ChestView? Chest
    {
        get => this.IsOpen(HudModalKind.Chest) ? _chest : null;
        set
        {
            _chest = value;
            this.SetOpen(HudModalKind.Chest, value is not null);
        }
    }

    /// <summary>Gets or sets the bag slot being dragged in the chest window, or -1.</summary>
    public int ChestDragBagSlot { get; set; } = -1;

    /// <summary>Gets or sets the chest slot being dragged in the chest window, or -1.</summary>
    public int ChestDragChestSlot { get; set; } = -1;

    /// <summary>Gets the chest to draw: the open one, or the last one while the window fades out.</summary>
    public ChestView? DisplayedChest => this.Chest ?? (this.ModalTransition.IsVisible ? _lastChest : null);

    /// <summary>Gets or sets the vault the guild vault window shows (ADR-085), or <see langword="null"/>.</summary>
    public GuildVaultContents? GuildVault
    {
        get => this.IsOpen(HudModalKind.GuildVault) ? _guildVault : null;
        set
        {
            _guildVault = value;
            this.SetOpen(HudModalKind.GuildVault, value is not null);
        }
    }

    /// <summary>Gets the vault to draw: the open one, or the last one while the window fades out.</summary>
    public GuildVaultContents? DisplayedGuildVault => this.GuildVault ?? (this.ModalTransition.IsVisible ? _lastGuildVault : null);

    /// <summary>Gets the guild vault window's own state.</summary>
    public GuildVaultViewState GuildVaultView { get; } = new();

    /// <summary>Gets or sets what the auction window shows (ADR-086), or <see langword="null"/>.</summary>
    public AuctionContents? Auction
    {
        get => this.IsOpen(HudModalKind.Auction) ? _auction : null;
        set
        {
            _auction = value;
            this.SetOpen(HudModalKind.Auction, value is not null);
        }
    }

    /// <summary>Gets the auction contents to draw: the open ones, or the last ones while the window fades out.</summary>
    public AuctionContents? DisplayedAuction => this.Auction ?? (this.ModalTransition.IsVisible ? _lastAuction : null);

    /// <summary>Gets the auction window's own state.</summary>
    public AuctionViewState AuctionView { get; } = new();

    /// <summary>Gets or sets what the open mail window shows (ADR-110).</summary>
    public MailContents? Mail
    {
        get => this.IsOpen(HudModalKind.Mail) ? _mail : null;
        set
        {
            _mail = value;
            this.SetOpen(HudModalKind.Mail, value is not null);
        }
    }

    /// <summary>Gets what the mail window draws, its closing animation included.</summary>
    public MailContents? DisplayedMail => this.Mail ?? (this.ModalTransition.IsVisible ? _lastMail : null);

    /// <summary>Gets the mail window's own state.</summary>
    public MailViewState MailView { get; } = new();

    /// <summary>Gets or sets the unopened letters the envelope shows.</summary>
    public int MailUnread { get; set; }

    /// <summary>Gets whether a text box of the mail window has the keyboard.</summary>
    public bool IsMailInputCapturingText => this.Mail is not null && this.MailView.IsCapturingText;

    /// <summary>Gets or sets the open player trade window's trade (ADR-059), or <see langword="null"/>.</summary>
    public PlayerTradeView? PlayerTrade
    {
        get => this.IsOpen(HudModalKind.PlayerTrade) ? _playerTrade : null;
        set
        {
            _playerTrade = value;
            this.SetOpen(HudModalKind.PlayerTrade, value is not null);
        }
    }

    /// <summary>Gets the trade to draw: the open one, or the last one while the window fades out.</summary>
    public PlayerTradeView? DisplayedPlayerTrade => this.PlayerTrade ?? (this.ModalTransition.IsVisible ? _lastPlayerTrade : null);

    /// <summary>Gets the players targeted recently (ADR-059), the focused one first; at most <see cref="PlayerTargetWidget.MaxTargets"/>.</summary>
    public List<ulong> PlayerTargets { get; } = new(PlayerTargetWidget.MaxTargets);

    /// <summary>
    /// Gets or sets which player target frame icons the local player can use (bit <c>i</c> = <see cref="PlayerTargetWidget.Icons"/>[i]):
    /// Trade and Whisper always, Add friend when the focused player is not a friend, Invite when the local rank may invite
    /// and the focused player is in no guild (ADR-060).
    /// </summary>
    public int PlayerTargetActions { get; set; } = PlayerTargetWidget.TradeOnly;

    /// <summary>Gets or sets the client time of the frame being drawn (one clock read per frame for the trade and duel UI).</summary>
    public DateTimeOffset FrameTime { get; set; } = DateTimeOffset.UtcNow;

    /// <summary>Gets or sets the trade requests that wait for an answer (ADR-059).</summary>
    public IReadOnlyList<PlayerTradeInviteView> TradeInvites { get; set; } = [];

    /// <summary>Gets or sets the local player's own trade request that waits, or <see langword="null"/>.</summary>
    internal Invitation? TradeRequest { get; set; }

    /// <summary>Gets the invitation cards above the minimap.</summary>
    internal InvitationStack Invitations { get; } = new();

    /// <summary>Gets what the banner of a running duel shows.</summary>
    internal DuelBoard DuelBoard { get; } = new();

    /// <summary>Gets or sets how the last duel ended, or <see langword="null"/>.</summary>
    internal DuelEnding? DuelEnding { get; set; }

    /// <summary>Gets or sets whether the treasure tracker's Give up waits for its second click (ADR-088).</summary>
    public bool TreasureConfirmingGiveUp { get; set; }

    /// <summary>Gets or sets the duel as last heard: an invitation, a countdown or a fight, or <see langword="null"/> (ADR-084).</summary>
    public DuelView? Duel { get; set; }

    /// <summary>Gets or sets the guild war the local player's guild is in (ADR-097).</summary>
    public GuildWarView? GuildWar { get; set; }

    /// <summary>Gets or sets whether the player's rank may answer a guild war, which the war panel's buttons ask (ADR-097).</summary>
    public bool CanAnswerGuildWar { get; set; }

    /// <summary>Gets or sets the local player's party (ADR-101); null when in none.</summary>
    public PartyView? Party { get; set; }

    /// <summary>Gets or sets the party pings shown now (ADR-122).</summary>
    public IReadOnlyList<PartyPingView> Pings { get; set; } = [];

    /// <summary>Focuses <paramref name="networkId"/> in <see cref="PlayerTargets"/>, adding it (and dropping the oldest) when new.</summary>
    /// <param name="networkId">The player's network id.</param>
    public void FocusPlayerTarget(ulong networkId)
    {
        _ = this.PlayerTargets.Remove(networkId);
        this.PlayerTargets.Insert(0, networkId);
        if (this.PlayerTargets.Count > PlayerTargetWidget.MaxTargets)
        {
            this.PlayerTargets.RemoveAt(this.PlayerTargets.Count - 1);
        }
    }

    /// <summary>Moves the focus to the next player in <see cref="PlayerTargets"/> (the focused one goes last).</summary>
    public void CyclePlayerTarget()
    {
        if (this.PlayerTargets.Count > 1)
        {
            ulong focused = this.PlayerTargets[0];
            this.PlayerTargets.RemoveAt(0);
            this.PlayerTargets.Add(focused);
        }
    }

    /// <summary>Gets or sets the inventory slot index currently held/carried by the cursor, or <c>-1</c>.</summary>
    public int CarriedInventorySlot { get; set; } = -1;

    /// <summary>Gets whether a stack hangs on the pointer in any window.</summary>
    internal bool IsCarryingStack =>
        this.CarriedInventorySlot >= 0 || this.CreativeCatalog.CarriedItemId != 0 || this.TradeDragSlot >= 0 || this.FurnaceDragSlot >= 0 ||
        this.ChestDragBagSlot >= 0 || this.ChestDragChestSlot >= 0 || this.GuildVaultView.DragBagSlot >= 0 || this.GuildVaultView.DragVaultSlot >= 0;

    /// <summary>Gets or sets whether the left button is held, which draws a window button as pressed.</summary>
    public bool PointerDown { get; set; }

    /// <summary>Gets the Architect Build Palette drawer state (<c>[B]</c>, ADR-046).</summary>
    public BuildPaletteState BuildPalette { get; } = new();

    /// <summary>
    /// Gets whether the build palette is on screen: it gives way to a window, and to the chat line while the player types,
    /// so that it is never drawn under the chat.
    /// </summary>
    public bool IsBuildPaletteShown => this.BuildPalette.IsOpen && !this.HasActiveModal && !this.Chat.InputLine.IsTyping;

    /// <summary>Gets the answers of the hotbar and skill slots.</summary>
    internal SlotReactions Reactions { get; } = new();

    /// <summary>Lets a hotbar slot answer its key or a click.</summary>
    public void PressHotbarSlot(int slot)
    {
        if (slot < SlotReactions.HotbarSlots)
        {
            this.Reactions.Press(slot);
        }
    }

    /// <summary>
    /// Gets or sets a death shown instead of the session's (screenshot preview only, <c>CARBON_UI_PREVIEW=death</c>).
    /// Visual only: nothing is sent to the server.
    /// </summary>
    public DeathView? DeathPreview { get; set; }

    /// <summary>
    /// Gets or sets a server link state shown instead of the session's (screenshot preview only,
    /// <c>CARBON_UI_PREVIEW=offline|reconnecting|signed-out</c>).
    /// </summary>
    public SessionLinkState? LinkPreview { get; set; }

    /// <summary>Optional preview override for testing resource-pack download progress banners.</summary>
    internal ModAssetSyncProgress? ModSyncPreview { get; set; }

    /// <summary>Gets or sets the interact-key prompt to draw this frame (hidden while a window is open).</summary>
    public InteractionPrompt? InteractPrompt { get; set; }

    /// <summary>Gets whether any full-screen modal (Player Window, Forge, Settings, Trader, Repair, Social or World Map) is open.</summary>
    public bool HasActiveModal => _openModals != 0 || this.Repair.IsOpen || this.Social.IsOpen;

    /// <summary>Gets the open/close animation of the full-screen modals (drawn only; input uses <see cref="HasActiveModal"/>).</summary>
    public ModalTransition ModalTransition { get; } = new();

    /// <summary>Gets the modal kind drawn this frame: the open one, or the last one while its close animation plays.</summary>
    public HudModalKind DisplayedModalKind { get; private set; }

    /// <summary>Gets the trader stock to draw while the trade window animates out; null when no close is playing.</summary>
    public TraderView? DisplayedTrader => this.Trader ?? (this.ModalTransition.IsVisible ? _lastTrader : null);

    /// <summary>
    /// Gets the repair view to draw: the live window while it is open, otherwise the snapshot taken on the last open frame
    /// (so the window can animate out). Input must keep using <see cref="RepairWindowState.IsOpen"/> on <see cref="Repair"/>.
    /// </summary>
    public RepairWindowState DisplayedRepair => this.Repair.IsOpen ? this.Repair : _repairSnapshot;

    /// <summary>Gets the highest-priority open modal kind, matching the dispatch's draw order.</summary>
    public HudModalKind CurrentModalKind => this.FirstOpen(HudComposition.WindowDrawPriority);

    /// <summary>Gets whether the modal <paramref name="kind"/> is open.</summary>
    /// <param name="kind">The modal kind.</param>
    /// <returns><see langword="true"/> while it is open; always <see langword="false"/> for <see cref="HudModalKind.None"/>.</returns>
    public bool IsOpen(HudModalKind kind) => kind switch
    {
        HudModalKind.Repair => this.Repair.IsOpen,
        HudModalKind.Social => this.Social.IsOpen,
        HudModalKind.None => false,
        HudModalKind.Settings or HudModalKind.Player or HudModalKind.Trade or HudModalKind.Forge or HudModalKind.WorldMap or
        HudModalKind.Furnace or HudModalKind.Chest or HudModalKind.GuildVault or HudModalKind.Auction or HudModalKind.Mail or
        HudModalKind.BountyBoard or HudModalKind.Codex or HudModalKind.Pets or HudModalKind.SkillMaster or HudModalKind.LuckyWheel or
        HudModalKind.Tower or HudModalKind.Quests or HudModalKind.Festival or HudModalKind.Rift or HudModalKind.Waystones or HudModalKind.PlayerTrade or
        _ => (_openModals & Bit(kind)) != 0,
    };

    /// <summary>Gets the first open kind in <paramref name="priority"/>, or <see cref="HudModalKind.None"/>.</summary>
    /// <param name="priority">Kinds, highest priority first.</param>
    /// <returns>The winning open kind.</returns>
    public HudModalKind FirstOpen(ReadOnlySpan<HudModalKind> priority)
    {
        for (int i = 0; i < priority.Length; i++)
        {
            if (this.IsOpen(priority[i]))
            {
                return priority[i];
            }
        }

        return HudModalKind.None;
    }

    private static int Bit(HudModalKind kind) => 1 << (int)kind;

    /// <summary>Opens or closes a window whose open state is its bit (every kind but Repair and Social, which keep their own).</summary>
    internal void SetOpen(HudModalKind kind, bool open)
    {
        // No typed password outlives the settings, and none stays behind another window that covers them (ADR-127).
        if (kind == HudModalKind.Settings ? !open : open)
        {
            this.AccountForm.Clear();
        }

        _openModals = open ? _openModals | Bit(kind) : _openModals & ~Bit(kind);
    }

    /// <summary>Steps the modal open/close animation once per frame and remembers which modal is being shown.</summary>
    /// <param name="frameDt">Frame seconds.</param>
    public void StepModalTransition(float frameDt)
    {
        bool open = this.HasActiveModal;
        if (open)
        {
            this.Chat.Menu.Close(); // a window has the screen, however it opened: no menu stays behind it
            this.DisplayedModalKind = this.CurrentModalKind;
            if (this.Trader is not null)
            {
                _lastTrader = this.Trader;
            }

            if (this.Furnace is not null)
            {
                _lastFurnace = this.Furnace;
            }

            if (this.Chest is not null)
            {
                _lastChest = this.Chest;
            }

            if (this.GuildVault is not null)
            {
                _lastGuildVault = this.GuildVault;
            }

            if (this.Auction is not null)
            {
                _lastAuction = this.Auction;
            }

            if (this.Mail is not null)
            {
                _lastMail = this.Mail;
            }

            if (this.PlayerTrade is not null)
            {
                _lastPlayerTrade = this.PlayerTrade;
            }

            // The live repair state changes every frame it is drawn (BuildPlan), so copy its display fields each open frame.
            // The copy is fixed-size, so this stays allocation-free.
            _repairSnapshot.CopyDisplayFrom(this.Repair);
        }

        this.ModalTransition.Step(open, frameDt);
    }

    /// <summary>Gets the chat panel's state (ADR-058).</summary>
    public ChatPanelState Chat { get; } = new();

    /// <summary>Gets the Social panel's state (ADR-060).</summary>
    public SocialModalState Social { get; } = new();

    /// <summary>Gets the Creative Mode item catalog state (ADR-078).</summary>
    internal Inventory.CreativeCatalogState CreativeCatalog { get; } = new();

    /// <summary>Gets the recipe search box of the crafting tab.</summary>
    public TextFieldBuffer CraftingSearch { get; } = new(maxLength: 32);

    /// <summary>Gets or sets whether the local player is currently in Creative Mode (ADR-078).</summary>
    public bool IsCreativeMode { get; set; }

    /// <summary>Gets whether the keyboard types text (Social input, map pin name, Creative search, or chat line): movement and hotkeys are off.</summary>
    public bool IsCapturingText =>
        this.IsSocialInputCapturingText ||
        this.IsWaystoneNameCapturingText ||
        this.IsWorldMapInputCapturingText ||
        this.IsCreativeSearchCapturingText ||
        this.IsCraftingSearchCapturingText ||
        this.IsAuctionInputCapturingText ||
        this.IsMailInputCapturingText ||
        this.IsAccountInputCapturingText ||
        this.Chat.InputLine.IsTyping;

    /// <summary>Gets whether the Creative Mode catalog search input currently captures keyboard text.</summary>
    public bool IsCreativeSearchCapturingText =>
        this.ShowPlayerModal &&
        this.ActivePlayerTab == PlayerModalTab.Inventory &&
        this.IsCreativeMode &&
        !this.CreativeCatalog.IsSurvivalTab &&
        this.CreativeCatalog.SearchInput.IsFocused;

    /// <summary>Gets whether the crafting recipe search has the keyboard.</summary>
    public bool IsCraftingSearchCapturingText =>
        this.ShowPlayerModal && this.ActivePlayerTab == PlayerModalTab.Crafting && this.CraftingSearch.IsFocused;

    /// <summary>Gets whether a text box of the auction window has the keyboard.</summary>
    public bool IsAuctionInputCapturingText => this.Auction is not null && this.AuctionView.IsCapturingText;

    /// <summary>Gets whether the Social modal currently captures text input.</summary>
    public bool IsSocialInputCapturingText => !this.IsSingleplayer && this.Social.IsCapturingText;

    /// <summary>Gets whether the World Map modal currently captures text input for naming a pin.</summary>
    public bool IsWorldMapInputCapturingText => this.ShowWorldMapModal && this.WorldMap.IsEditingPinName;

    /// <summary>Returns whether <paramref name="world"/> currently has at least one accessible class skill.</summary>
    public bool HasAccessibleClassSkills(IWorldCombatView world)
    {
        ArgumentNullException.ThrowIfNull(world);
        return PlayerModalTabs.HasClassSkills(world, _skillScratch);
    }

    /// <summary>
    /// Opens or switches to <paramref name="tab"/>, or closes the player modal if already viewing <paramref name="tab"/>.
    /// Returns <see langword="false"/> if <paramref name="tab"/> is <see cref="PlayerModalTab.Skills"/> and the character has no class skills.
    /// </summary>
    public bool OpenOrTogglePlayerTab(IWorldCombatView world, PlayerModalTab tab)
    {
        ArgumentNullException.ThrowIfNull(world);
        if (tab == PlayerModalTab.Skills && !this.HasAccessibleClassSkills(world))
        {
            return false;
        }

        // A reopened window does not take the keyboard by itself.
        this.CraftingSearch.IsFocused = false;
        if (this.ShowPlayerModal && this.ActivePlayerTab == tab)
        {
            this.ShowPlayerModal = false;
            this.ReturnToInventoryOnClose = false;
            this.Trader = null;
            this.CarriedInventorySlot = -1;
            this.CreativeCatalog.SearchInput.IsFocused = false;
            this.CreativeCatalog.ClearCarried();
            return true;
        }

        this.ReturnToInventoryOnClose = false;
        this.ShowForgeModal = false;
        this.ShowSettingsModal = false;
        this.ShowWorldMapModal = false;
        this.ShowBountyBoardModal = false;
        this.ShowCodexModal = false;
        this.ShowPetModal = false;
        this.ShowSkillMasterModal = false;
        this.ShowLuckyWheelModal = false;
        this.ShowTowerModal = false;
        this.ShowQuestModal = false;
        this.ShowFestivalModal = false;
        this.ShowRiftModal = false;
        this.ShowWaystoneModal = false;
        this.WorldMap.OnClosed();
        this.Social.Close();
        this.Trader = null;
        this.Furnace = null;
        this.FurnaceDragSlot = -1;
        this.GuildVault = null;
        this.Auction = null;
        this.Mail = null;
        this.Chest = null;
        this.ChestDragBagSlot = -1;
        this.ChestDragChestSlot = -1;
        this.PlayerTrade = null;
        this.Repair.Close();
        this.ShowPlayerModal = true;
        this.ActivePlayerTab = tab;
        if (tab != PlayerModalTab.Inventory)
        {
            this.CarriedInventorySlot = -1;
        }

        return true;
    }

    /// <summary>Closes every window and opens the Settings modal.</summary>
    public void OpenSettings()
    {
        this.CloseAllModals();
        this.ShowSettingsModal = true;
    }

    /// <summary>Closes every window and opens the Fortune Teller's Lucky Wheel modal (ADR-082).</summary>
    public void OpenLuckyWheel(ulong npcNetworkId)
    {
        this.CloseAllModals();
        this.LuckyWheelNpcNetworkId = npcNetworkId;
        this.ShowLuckyWheelModal = true;
    }

    /// <summary>Gets or sets the NPC network ID for the open challenge tower window (ADR-095).</summary>
    public ulong TowerNpcNetworkId { get; set; }

    /// <summary>Gets or sets whether the challenge tower window is open.</summary>
    public bool ShowTowerModal
    {
        get => this.IsOpen(HudModalKind.Tower);
        set => this.SetOpen(HudModalKind.Tower, value);
    }

    /// <summary>Closes every window and opens the challenge tower window.</summary>
    public void OpenTower(ulong npcNetworkId)
    {
        this.CloseAllModals();
        this.TowerNpcNetworkId = npcNetworkId;
        this.ShowTowerModal = true;
    }

    /// <summary>Gets or sets the NPC the quest book was opened by talking to; 0 when opened by its key (ADR-107).</summary>
    public ulong QuestNpcNetworkId { get; set; }

    /// <summary>Gets or sets whether the quest book is open.</summary>
    public bool ShowQuestModal
    {
        get => this.IsOpen(HudModalKind.Quests);
        set => this.SetOpen(HudModalKind.Quests, value);
    }

    /// <summary>Closes every window and opens the quest book.</summary>
    public void OpenQuests(ulong npcNetworkId)
    {
        this.CloseAllModals();
        this.QuestNpcNetworkId = npcNetworkId;
        this.ShowQuestModal = true;
    }

    /// <summary>Gets or sets the network id of the festival keeper whose shop is open (ADR-109).</summary>
    public ulong FestivalKeeperNetworkId { get; set; }

    /// <summary>Gets or sets whether the festival shop is open.</summary>
    public bool ShowFestivalModal
    {
        get => this.IsOpen(HudModalKind.Festival);
        set => this.SetOpen(HudModalKind.Festival, value);
    }

    /// <summary>Gets how many times the festival shop has been opened.</summary>
    public int FestivalVisit { get; private set; }

    /// <summary>Closes every window and opens the festival shop.</summary>
    public void OpenFestival(ulong keeperNetworkId)
    {
        this.CloseAllModals();
        this.FestivalKeeperNetworkId = keeperNetworkId;
        this.FestivalVisit++;
        this.ShowFestivalModal = true;
    }

    /// <summary>Gets or sets the NPC network ID of the Rift Keeper the window was opened at (ADR-106).</summary>
    public ulong RiftNpcNetworkId { get; set; }

    /// <summary>Gets or sets the tier chosen in the rift window; 0 for the highest the player may open.</summary>
    public int RiftTier { get; set; }

    /// <summary>Gets or sets whether the rift window is open.</summary>
    public bool ShowRiftModal
    {
        get => this.IsOpen(HudModalKind.Rift);
        set => this.SetOpen(HudModalKind.Rift, value);
    }

    /// <summary>Closes every window and opens the rift window.</summary>
    public void OpenRift(ulong npcNetworkId)
    {
        this.CloseAllModals();
        this.RiftNpcNetworkId = npcNetworkId;
        this.RiftTier = 0;
        this.ShowRiftModal = true;
    }

    /// <summary>Gets or sets whether the waystone window is open (ADR-126).</summary>
    public bool ShowWaystoneModal
    {
        get => this.IsOpen(HudModalKind.Waystones);
        set => this.SetOpen(HudModalKind.Waystones, value);
    }

    /// <summary>Gets the tile of the waystone the window was opened at.</summary>
    public (int TileX, int TileY) WaystoneTile { get; private set; }

    /// <summary>Gets or sets the page of destinations shown.</summary>
    public int WaystonePage { get; set; }

    /// <summary>Gets the new name being typed for the waystone used.</summary>
    public TextFieldBuffer WaystoneName { get; } = new(Carbon.Contracts.Maps.WaystoneLimits.MaxNameLength, Travel.WaystoneNameLetters.Accept);

    /// <summary>Gets whether the waystone name field takes the typed characters.</summary>
    public bool IsWaystoneNameCapturingText => this.ShowWaystoneModal && this.WaystoneName.IsFocused;

    /// <summary>Closes every window and opens the waystone window.</summary>
    public void OpenWaystone(int tileX, int tileY)
    {
        this.CloseAllModals();
        this.WaystoneTile = (tileX, tileY);
        this.WaystonePage = 0;
        this.WaystoneName.Clear();
        this.WaystoneName.IsFocused = false;
        this.ShowWaystoneModal = true;
    }

    /// <summary>Leaves a page opened from the inventory back to it; closes the player window otherwise.</summary>
    public void CloseOrReturnFromPopupTab()
    {
        if (this.ReturnToInventoryOnClose)
        {
            this.ReturnToInventoryOnClose = false;
            this.ActivePlayerTab = PlayerModalTab.Inventory;
        }
        else
        {
            this.ShowPlayerModal = false;
        }
    }

    /// <summary>Closes all active modals cleanly.</summary>
    public void CloseAllModals(bool keepSettings = false)
    {
        // Every window's bit at once, so a new window needs no line here.
        _openModals &= keepSettings ? Bit(HudModalKind.Settings) : 0;
        if (!keepSettings)
        {
            this.AccountForm.Clear();
        }

        this.ReturnToInventoryOnClose = false;
        this.WorldMap.OnClosed();
        this.Social.Close();
        this.Trader = null;
        this.GuildVault = null;
        this.Auction = null;
        this.Mail = null;
        this.Furnace = null;
        this.FurnaceDragSlot = -1;
        this.Chest = null;
        this.ChestDragBagSlot = -1;
        this.ChestDragChestSlot = -1;
        this.PlayerTrade = null;
        this.Repair.Close();
        this.CarriedInventorySlot = -1;
    }
}
