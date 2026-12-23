// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Hud.Quests;
using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Hud.Auction;
using Carbon.Desktop.Hud.Mail;
using Carbon.Desktop.Abstractions.Auction;
using Carbon.Contracts.Items;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Hud.Bounties;
using Carbon.Desktop.Hud.PlayerTrade;
using Carbon.Desktop.Hud.Repair;
using Carbon.Desktop.Hud.Smelting;
using Carbon.Desktop.Hud.Storage;
using Carbon.Desktop.Hud.Rift;
using Carbon.Desktop.Hud.Tower;
using Carbon.Items.Catalog;
using Carbon.Desktop.Hud.Banners;
using Carbon.Desktop.Hud.Character;
using Carbon.Desktop.Hud.Codex;
using Carbon.Desktop.Hud.Crafting;
using Carbon.Desktop.Hud.Inventory;
using Carbon.Desktop.Hud.LuckyWheel;
using Carbon.Desktop.Hud.Pets;
using Carbon.Desktop.Hud.Minimap.WorldMap;
using Carbon.Desktop.Hud.Settings;
using Carbon.Desktop.Hud.Social;
using Carbon.Desktop.Hud.Trade;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Containers;
using Carbon.Items.Sockets;
using Carbon.Items.Tower;

namespace Carbon.Desktop.Hud;

/// <summary>
/// Keyboard focus inside the top window (<c>docs/art/hud-ui.md</c>, "Keyboard"): Tab walks the window's controls and Enter
/// presses the focused one through the same click handlers the mouse uses. The rectangles are the ones the windows draw
/// and hit-test, collected only when a key asks for them.
/// </summary>
public sealed partial class HudInput
{
    private readonly List<RectangleF> _focusTargets = new(96);
    private int _focusIndex = -1;
    private int _focusLayer;
    private RectangleF _focusRect;

    /// <summary>Gets the focused control in canvas units, or <see langword="null"/> when nothing has focus.</summary>
    internal RectangleF? FocusedRect => _focusIndex >= 0 && _focusLayer == this.FocusLayer() ? _focusRect : null;

    /// <summary>Drops the keyboard focus (a click or a scroll moved what was under it).</summary>
    public void ClearFocus() => _focusIndex = -1;

    /// <summary>Moves the focus to the next control of the top window, or the previous one; wraps at both ends.</summary>
    public void MoveFocus(IWorldSession world, bool backwards, int windowWidth, int windowHeight)
    {
        ArgumentNullException.ThrowIfNull(world);
        int layer = this.FocusLayer();
        if (layer != _focusLayer)
        {
            _focusLayer = layer;
            _focusIndex = -1;
        }

        int count = this.CollectFocusTargets(world, windowWidth, windowHeight);
        if (count == 0)
        {
            _focusIndex = -1;
            return;
        }

        _focusIndex = _focusIndex < 0
            ? (backwards ? count - 1 : 0)
            : (_focusIndex + (backwards ? count - 1 : 1)) % count;
        _focusRect = _focusTargets[_focusIndex];
    }

    /// <summary>
    /// Drops the focus when another layer is on top or the control under the ring is no longer the one focused, so Enter
    /// never presses what the ring is not on.
    /// </summary>
    public void ValidateFocus(IWorldSession world, int windowWidth, int windowHeight)
    {
        ArgumentNullException.ThrowIfNull(world);
        if (_focusIndex >= 0 &&
            (_focusLayer != this.FocusLayer() ||
             _focusIndex >= this.CollectFocusTargets(world, windowWidth, windowHeight) ||
             !_focusTargets[_focusIndex].Equals(_focusRect)))
        {
            _focusIndex = -1;
        }
    }

    /// <summary>Returns the window-pixel centre of the focused control, where Enter clicks.</summary>
    public bool TryGetFocusPoint(IWorldSession world, int windowWidth, int windowHeight, out Vector2 point)
    {
        ArgumentNullException.ThrowIfNull(world);
        point = default;
        this.ValidateFocus(world, windowWidth, windowHeight);
        if (_focusIndex < 0)
        {
            return false;
        }

        point = _resources.UiScale.ToWindow(new Vector2(
            _focusRect.X + (_focusRect.Width * 0.5f),
            _focusRect.Y + (_focusRect.Height * 0.5f)));
        return true;
    }

    /// <summary>
    /// Returns where Enter clicks in a dialog that has no focus and whose confirm button is not a click already routed to
    /// Enter: the local cheats question. Dialogs that destroy or spend have no default.
    /// </summary>
    public bool TryGetDefaultConfirmPoint(int windowWidth, int windowHeight, out Vector2 point)
    {
        point = default;
        if (_state.CurrentModalKind != HudModalKind.Settings || !_settingsModal.IsConfirmingLocalCheats)
        {
            return false;
        }

        (_, int width, int height) = this.ToCanvas(Vector2.Zero, windowWidth, windowHeight);
        RectangleF dialog = SettingsModalLayout.GetCheatsConfirmDialogRect(width, height);
        RectangleF accept = SettingsModalLayout.GetCheatsConfirmAcceptRect(in dialog);
        point = _resources.UiScale.ToWindow(new Vector2(accept.X + (accept.Width * 0.5f), accept.Y + (accept.Height * 0.5f)));
        return true;
    }

    // Changes whenever another window, tab, page or dialog is on top, so focus never carries over to it.
    private int FocusLayer()
    {
        HudModalKind kind = _state.CurrentModalKind;
        int page = kind switch
        {
            HudModalKind.Settings => ((int)_settingsModal.CurrentPage << 1) | (_settingsModal.IsConfirmingLocalCheats ? 1 : 0),
            HudModalKind.Player => ((int)_state.ActivePlayerTab << 4) |
                                   (_characterModal.IsRespecPopupOpen ? 1 : 0) |
                                   (_characterModal.UpgradePopupAttribute is not null ? 2 : 0) |
                                   (_bagModal.Dialog.IsOpen ? 4 : 0),
            HudModalKind.Codex => (int)_state.Codex.ActiveTab,
            HudModalKind.Social => ((int)_state.Social.ActiveTab << 1) | (_state.Social.HasConfirmDialog ? 1 : 0),
            HudModalKind.Forge => _forgeModal.EnchantMode ? 1 : _forgeModal.SocketMode ? 2 : 0,
            HudModalKind.LuckyWheel => _modalDispatch.LuckyWheelModal.IsShowcaseOpen ? 1 : 0,
            HudModalKind.Pets => _modalDispatch.PetWindow.IsReleaseArmed ? 1 : 0,
            HudModalKind.GuildVault => _state.GuildVaultView.ShowLog ? 1 : 0,
            HudModalKind.Auction => (int)_state.AuctionView.Tab,
            HudModalKind.Mail => (int)_state.MailView.Tab,
            HudModalKind.None or HudModalKind.Trade or HudModalKind.Repair or HudModalKind.WorldMap or HudModalKind.Furnace or
            HudModalKind.Chest or HudModalKind.BountyBoard or HudModalKind.SkillMaster or HudModalKind.PlayerTrade or HudModalKind.Tower or HudModalKind.Festival or HudModalKind.Quests or HudModalKind.Rift or _ => 0,
        };
        return ((int)kind << 8) | page;
    }

    private void Add(in RectangleF rect)
    {
        if (rect.Width > 0f && rect.Height > 0f)
        {
            _focusTargets.Add(rect);
        }
    }

    /// <summary>Fills the focus list for the top window (or the death screen) and returns how many controls it holds.</summary>
    private int CollectFocusTargets(IWorldSession world, int windowWidth, int windowHeight)
    {
        _focusTargets.Clear();
        (_, int width, int height) = this.ToCanvas(Vector2.Zero, windowWidth, windowHeight);
        if (!_state.IsVisible || width <= 0 || height <= 0)
        {
            return 0;
        }

        if (world.LocalDeath is not null)
        {
            this.Add(DeathScreenWidget.GetRespawnButtonRect(width, height));
            if (world.LocalPlayerDiamonds >= 1L)
            {
                this.Add(DeathScreenWidget.GetReviveInPlaceButtonRect(width, height));
            }

            return _focusTargets.Count;
        }

        switch (_state.CurrentModalKind)
        {
            case HudModalKind.Settings:
                this.CollectSettings(width, height);
                break;
            case HudModalKind.Player:
                this.CollectPlayer(world, width, height);
                break;
            case HudModalKind.Trade:
                this.CollectTrade(world, width, height);
                break;
            case HudModalKind.Repair:
                {
                    (float ox, float oy) = RepairLayout.Origin(width, height);
                    for (int i = 0; i < RepairLayout.MaxRows; i++)
                    {
                        this.Add(RepairLayout.ItemRow(ox, oy, i));
                    }

                    this.Add(RepairLayout.FullButtonRect(ox, oy));
                    this.Add(RepairLayout.PartialButtonRect(ox, oy));
                    this.Add(RepairLayout.CloseRect(ox, oy));
                    break;
                }

            case HudModalKind.Forge:
                this.CollectForge(world, width, height);
                break;
            case HudModalKind.Furnace:
                {
                    (float ox, float oy) = FurnaceLayout.Origin(width, height);
                    this.Add(FurnaceLayout.CloseRect(ox, oy));
                    break;
                }

            case HudModalKind.Chest:
                {
                    int capacity = _state.Chest?.Capacity ?? ChestLayout.SingleChestSlots;
                    (float ox, float oy) = ChestLayout.Origin(width, height, capacity);
                    this.Add(ChestLayout.CloseRect(ox, oy));
                    break;
                }

            case HudModalKind.BountyBoard:
                {
                    (float ox, float oy) = BountyBoardLayout.Origin(width, height);
                    for (int i = 0; i < BountyBoardLayout.MaxSlots; i++)
                    {
                        this.Add(BountyBoardLayout.ActionRect(BountyBoardLayout.CardRect(ox, oy, i)));
                    }

                    this.Add(BountyBoardLayout.CloseRect(ox, oy));
                    break;
                }

            case HudModalKind.Quests:
                {
                    RectangleF panel = QuestWindowLayout.Panel(width, height);
                    this.Add(QuestWindowLayout.Primary(in panel));
                    this.Add(QuestWindowLayout.Track(in panel));
                    this.Add(QuestWindowLayout.Close(in panel));
                }

                break;
            case HudModalKind.Tower:
                this.CollectTower(world, width, height);
                break;
            case HudModalKind.Rift:
                this.CollectRift(world, width, height);
                break;
            case HudModalKind.Mail:
                this.CollectMail(width, height);
                break;
            case HudModalKind.Festival:
                this.CollectFestival(world, width, height);
                break;
            case HudModalKind.Auction:
                this.CollectAuction(world, width, height);
                break;
            case HudModalKind.GuildVault:
                this.CollectGuildVault(width, height);
                break;
            case HudModalKind.PlayerTrade:
                this.CollectPlayerTrade(width, height);
                break;
            case HudModalKind.Codex:
                this.CollectCodex(width, height);
                break;
            case HudModalKind.Pets:
                for (int i = 0; i < world.Pets.Slots.Count; i++)
                {
                    this.Add(PetWindowLayout.Row(width, height, i));
                }

                for (int i = 0; i < 3 && world.Pets.Slots.Count > 0; i++)
                {
                    this.Add(PetWindowLayout.Button(width, height, i));
                }

                this.Add(PetWindowLayout.Close(width, height));
                break;
            case HudModalKind.SkillMaster:
                {
                    PlayerModalLayout layout = PlayerModalTabs.ComputeSkillsLayout(width, height);
                    this.Add(ClassSkillsLayout.GetTabRect(in layout, 0));
                    this.Add(ClassSkillsLayout.GetTabRect(in layout, 1));
                    for (int i = 0; i < ClassSkillsLayout.MaxRenderedCards; i++)
                    {
                        this.Add(ClassSkillsLayout.GetTrainButtonRect(in layout, i));
                    }

                    this.Add(SkillMasterModalWidget.GetShopButtonRect(in layout));
                    this.Add(SkillMasterModalWidget.GetCancelButtonRect(in layout));
                    this.Add(SkillMasterModalWidget.GetSkipButtonRect(in layout));
                    this.Add(SkillMasterModalWidget.GetCloseRect(in layout));
                    break;
                }

            case HudModalKind.LuckyWheel:
                {
                    (float ox, float oy) = LuckyWheelModalWidget.Origin(width, height);
                    if (_modalDispatch.LuckyWheelModal.IsShowcaseOpen)
                    {
                        this.Add(LuckyWheelModalWidget.GetShowcaseDismissRect(ox, oy));
                        break;
                    }

                    this.Add(LuckyWheelModalWidget.GetSingleSpinButtonRect(ox, oy));
                    this.Add(LuckyWheelModalWidget.GetMultiSpinButtonRect(ox, oy));
                    this.Add(LuckyWheelModalWidget.CloseRect(ox, oy));
                    break;
                }

            case HudModalKind.WorldMap:
                this.CollectWorldMap(width, height);
                break;
            case HudModalKind.Social:
                this.CollectSocial(width, height);
                break;
            case HudModalKind.None:
            default:
                break;
        }

        return _focusTargets.Count;
    }

    private void CollectSettings(int width, int height)
    {
        bool solo = _state.IsSingleplayer;
        SettingsPage page = _settingsModal.CurrentPage;
        if (_settingsModal.IsConfirmingLocalCheats)
        {
            RectangleF dialog = SettingsModalLayout.GetCheatsConfirmDialogRect(width, height);
            this.Add(SettingsModalLayout.GetCheatsConfirmCancelRect(in dialog));
            this.Add(SettingsModalLayout.GetCheatsConfirmAcceptRect(in dialog));
            return;
        }

        (float ox, float oy, float panelW, _) = SettingsModalLayout.Frame(page, width, height, solo);
        switch (page)
        {
            case SettingsPage.Menu:
                this.Add(SettingsModalLayout.GetMenuBackToGameRect(ox, oy));
                this.Add(SettingsModalLayout.GetMenuOptionsRect(ox, oy));
                this.Add(SettingsModalLayout.GetMenuAudioRect(ox, oy));
                this.Add(SettingsModalLayout.GetMenuControlsRect(ox, oy));
                this.Add(SettingsModalLayout.GetMenuLanguageRect(ox, oy));
                this.Add(SettingsModalLayout.GetMenuModsRect(ox, oy));
                this.Add(SettingsModalLayout.GetMenuReturnToTitleRect(ox, oy));
                break;
            case SettingsPage.Options:
                for (int i = 0; i < SettingsOptionsPage.OptionCount; i++)
                {
                    this.Add(SettingsModalLayout.GetOptionButtonRect(ox, oy, i / 2, i % 2));
                }

                if (solo)
                {
                    this.Add(SettingsModalLayout.GetLocalCheatsButtonRect(ox, oy));
                    this.Add(SettingsModalLayout.GetLocalGameModeButtonRect(ox, oy));
                }

                break;
            case SettingsPage.Audio:
                // The sliders take their value from where they are clicked, so Enter has no value to give them.
                for (int i = SettingsAudioPage.AudioSliderCount; i < SettingsAudioPage.AudioOptionCount; i++)
                {
                    this.Add(SettingsModalLayout.GetOptionButtonRect(ox, oy, i / 2, i % 2));
                }

                break;
            case SettingsPage.Mods:
                for (int i = 0; i < SettingsModsPage.VisibleRows; i++)
                {
                    this.Add(SettingsModsPage.ComputeAvailableRowRect(ox, oy, i));
                }

                break;
            case SettingsPage.Controls:
            default:
                break;
        }

        if (page != SettingsPage.Menu)
        {
            this.Add(SettingsModalLayout.GetDoneButtonRect(ox, oy, panelW, page, solo));
        }

        this.Add(_settingsModal.CloseRect(width, height, solo));
    }

    private void CollectPlayer(IWorldSession world, int width, int height)
    {
        switch (_state.ActivePlayerTab)
        {
            case PlayerModalTab.Inventory:
                {
                    PlayerModalLayout layout = PlayerModalTabs.ComputeInventoryLayout(width, height, world.IsLocalPlayerCreative);
                    if (_bagModal.Dialog.IsOpen)
                    {
                        this.Add(InventoryConfirmDialog.GetButtonRect(in layout, InventoryDialogButton.Cancel));
                        this.Add(InventoryConfirmDialog.GetButtonRect(in layout, InventoryDialogButton.Minus));
                        this.Add(InventoryConfirmDialog.GetButtonRect(in layout, InventoryDialogButton.Plus));
                        this.Add(InventoryConfirmDialog.GetButtonRect(in layout, InventoryDialogButton.Confirm));
                        return;
                    }

                    // No item slot takes focus here or in a chest, furnace or vault: a click there picks up or moves
                    // the stack, and Enter must never do that by itself.
                    this.Add(InventoryModalLayout.GetCharacterDetailsButtonRect(in layout));
                    this.Add(InventoryModalLayout.GetSkillsButtonRect(in layout));
                    this.Add(UiWindowFrame.CloseRect(new RectangleF(layout.Ox, layout.Oy, layout.PanelW, layout.PanelH)));
                    break;
                }

            case PlayerModalTab.Character:
                {
                    PlayerModalLayout layout = PlayerModalTabs.ComputeCompactLayout(width, height);
                    if (_characterModal.IsRespecPopupOpen)
                    {
                        RectangleF popup = RespecConfirmPopupWidget.GetPopupRect(in layout);
                        this.Add(RespecConfirmPopupWidget.GetCancelButtonRect(in popup, layout.Scale));
                        this.Add(RespecConfirmPopupWidget.GetConfirmButtonRect(in popup, layout.Scale));
                        return;
                    }

                    if (_characterModal.UpgradePopupAttribute is not null)
                    {
                        RectangleF card = CharacterSheetModalWidget.GetRightCardRect(in layout);
                        RectangleF popup = AttributeUpgradePopupWidget.GetPopupRect(in card, layout.Scale);
                        for (int i = 0; i < AttributeUpgradePopupWidget.MaxChoices; i++)
                        {
                            this.Add(AttributeUpgradePopupWidget.GetChoiceRect(in popup, i, layout.Scale));
                        }

                        return;
                    }

                    for (int i = 0; i < CharacterSheetModalWidget.VisibleAttributeRows; i++)
                    {
                        this.Add(CharacterSheetModalWidget.GetStatPlusRect(in layout, i));
                    }

                    this.Add(CharacterSheetModalWidget.GetRespecButtonRect(in layout));
                    this.Add(PlayerModalTabs.GetBackToInventoryButtonRect(in layout));
                    this.Add(UiWindowFrame.CloseRect(PlayerModalTabs.WindowRect(in layout), layout.Scale));
                    break;
                }

            case PlayerModalTab.Skills:
                {
                    PlayerModalLayout layout = PlayerModalTabs.ComputeSkillsLayout(width, height);
                    this.Add(ClassSkillsLayout.GetTabRect(in layout, 0));
                    this.Add(ClassSkillsLayout.GetTabRect(in layout, 1));
                    for (int i = 0; i < ClassSkillsLayout.MaxRenderedCards; i++)
                    {
                        this.Add(ClassSkillsLayout.GetCardRect(in layout, i));
                        this.Add(ClassSkillsLayout.GetUpgradeButtonRect(in layout, i));
                    }

                    this.Add(PlayerModalTabs.GetBackToInventoryButtonRect(in layout));
                    this.Add(UiWindowFrame.CloseRect(PlayerModalTabs.WindowRect(in layout), layout.Scale));
                    break;
                }

            case PlayerModalTab.Crafting:
                {
                    PlayerModalLayout layout = PlayerModalTabs.ComputeCraftingLayout(width, height);
                    for (int i = 0; i < CraftingModalWidget.FilterTabCount; i++)
                    {
                        this.Add(CraftingModalLayout.GetFilterTabRect(in layout, i));
                    }

                    this.Add(CraftingModalLayout.GetCraftableFilterRect(in layout));
                    for (int i = 0; i < CraftingModalWidget.MaxVisibleCards; i++)
                    {
                        this.Add(CraftingModalLayout.GetRecipeRowRect(in layout, i));
                    }

                    this.Add(CraftingModalLayout.GetCraft1ButtonRect(in layout));
                    this.Add(CraftingModalLayout.GetCraft5ButtonRect(in layout));
                    break;
                }

            default:
                break;
        }
    }

    private void CollectTrade(IWorldSession world, int width, int height)
    {
        TradeModalLayout layout = TradeModalLayout.BuildLayout(width, height, _state.Trader?.ItemIds.Length ?? 0, _state.TradeStockScrollOffset);
        for (int i = 0; i < layout.VisibleStock; i++)
        {
            this.Add(layout.StockRow(i));
        }

        Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        world.CopyInventorySlots(slots);
        for (int i = 0; i < PlayerInventoryLayout.BagLimit; i++)
        {
            if (!slots[i].IsEmpty)
            {
                this.Add(layout.BagCell(i));
            }
        }

        this.Add(TradeModalLayout.ClearRect(layout.CartCard));
        this.Add(TradeModalLayout.ActionRect(layout.CartCard));
        this.Add(TradeModalLayout.ClearRect(layout.SellCard));
        this.Add(TradeModalLayout.ActionRect(layout.SellCard));
        this.Add(layout.RepairButton);
        this.Add(layout.EnhanceButton);
        this.Add(layout.CloseButton);
    }

    private void CollectForge(IWorldSession world, int width, int height)
    {
        (float ox, float oy) = ForgeAnvilLayout.ComputeOrigin(width, height);
        for (int tab = 0; tab < ForgeAnvilLayout.TabCount; tab++)
        {
            this.Add(ForgeAnvilLayout.GetTabRect(ox, oy, tab));
        }

        for (int i = 0; i < ForgeAnvilLayout.MaxVisibleGearRows; i++)
        {
            this.Add(ForgeAnvilLayout.GetGearRowRect(ox, oy, i));
        }

        if (_forgeModal.EnchantMode)
        {
            for (int i = 0; i < EnchantingLayout.ChoiceCount; i++)
            {
                this.Add(EnchantingLayout.ChoiceRect(ox, oy, i));
            }
        }
        else if (_forgeModal.SocketMode)
        {
            int sockets = _forgeModal.Sockets.SocketCount;
            for (int i = 0; i < sockets; i++)
            {
                this.Add(SocketLayout.SocketRect(ox, oy, i));
            }

            for (byte code = 1; sockets > 0 && code <= Gem.MaxCode; code++)
            {
                this.Add(SocketLayout.GemRect(ox, oy, new Gem(code)));
            }

            this.Add(ForgeAnvilLayout.GetForgeButtonRect(ox, oy));
        }
        else
        {
            int protections = world.Items.Rules.Enhancement.Protections.Length;
            for (int i = 0; i < protections; i++)
            {
                this.Add(ForgeAnvilLayout.GetProtectionRect(ox, oy, i, protections));
            }

            this.Add(ForgeAnvilLayout.GetForgeButtonRect(ox, oy));
        }

        this.Add(ForgeAnvilLayout.GetCloseButtonRect(ox, oy));
    }

    private void CollectPlayerTrade(int width, int height)
    {
        (float ox, float oy) = PlayerTradeLayout.Origin(width, height);
        for (int i = 0; i < PlayerInventoryLayout.BagLimit; i++)
        {
            this.Add(PlayerTradeLayout.BagRect(ox, oy, i));
        }

        for (int i = 0; i < PlayerTradeLayout.OfferColumns * PlayerTradeLayout.OfferColumns; i++)
        {
            this.Add(PlayerTradeLayout.OfferRect(ox, oy, mine: true, i));
        }

        for (int i = 0; i < PlayerTradeLayout.GoldChipCount; i++)
        {
            this.Add(PlayerTradeLayout.GoldChipRect(ox, oy, i));
        }

        this.Add(PlayerTradeLayout.ButtonRect(ox, oy, PlayerTradeTarget.Lock));
        this.Add(PlayerTradeLayout.ButtonRect(ox, oy, PlayerTradeTarget.Confirm));
        this.Add(PlayerTradeLayout.ButtonRect(ox, oy, PlayerTradeTarget.Cancel));
        this.Add(PlayerTradeLayout.CloseRect(ox, oy));
    }

    private void CollectFestival(IWorldSession world, int width, int height)
    {
        RectangleF panel = Festivals.FestivalWindowLayout.Panel(width, height);
        int offers = world.Festivals.Get(world.Season.Season)?.Offers.Length ?? 0;
        for (int i = 0; i < offers && i < Festivals.FestivalWindowLayout.MaxRows; i++)
        {
            RectangleF row = Festivals.FestivalWindowLayout.Row(in panel, i);
            this.Add(Festivals.FestivalWindowLayout.Buy(in row));
        }

        this.Add(Festivals.FestivalWindowLayout.Close(in panel));
    }

    private void CollectRift(IWorldSession world, int width, int height)
    {
        RiftView view = world.Rift;
        RectangleF panel = RiftWindowLayout.Panel(width, height);
        if (view.Phase == RiftPhase.Offer)
        {
            if (RiftModalWidget.CanAgree(in view))
            {
                this.Add(RiftWindowLayout.Agree(in panel));
            }

            this.Add(RiftWindowLayout.Decline(in panel));
        }
        else if (view.Phase == RiftPhase.Ended)
        {
            this.Add(RiftWindowLayout.Primary(in panel));
        }
        else if (view.HasProgress)
        {
            this.Add(RiftWindowLayout.TierDown(in panel));
            this.Add(RiftWindowLayout.TierUp(in panel));
            this.Add(RiftWindowLayout.Primary(in panel));
        }

        this.Add(RiftWindowLayout.Close(in panel));
    }

    private void CollectTower(IWorldSession world, int width, int height)
    {
        TowerView view = world.Tower;
        RectangleF panel = TowerWindowLayout.Panel(width, height);
        for (int i = 0; view.HasProgress && i < TowerRules.MilestoneCount; i++)
        {
            if (TowerRules.CanStartAt(TowerModalWidget.StartFloor(i), view.HighestFloor))
            {
                this.Add(TowerWindowLayout.Start(in panel, i));
            }
        }

        for (int i = 0; view.HasProgress && i < TowerRules.MilestoneCount; i++)
        {
            if (TowerModalWidget.CanClaim(in view, i))
            {
                RectangleF row = TowerWindowLayout.Row(in panel, i);
                this.Add(TowerWindowLayout.Claim(in row));
            }
        }

        this.Add(TowerWindowLayout.Close(in panel));
    }

    private void CollectMail(int width, int height)
    {
        if (_state.Mail is not { } contents)
        {
            return;
        }

        (float ox, float oy) = MailLayout.Origin(width, height);
        this.Add(MailLayout.TabRect(ox, oy, 0));
        this.Add(MailLayout.TabRect(ox, oy, 1));
        if (_state.MailView.Tab == MailTab.Inbox)
        {
            for (int i = 0; i < contents.Letters.Count && i < MailLimits.PageSize; i++)
            {
                this.Add(MailLayout.LetterRect(ox, oy, i));
            }

            if (MailLabels.Opened(contents, _state.MailView) is { } opened)
            {
                this.Add(opened.HasContents ? MailLayout.ClaimRect(ox, oy) : MailLayout.DeleteRect(ox, oy));
            }

            this.Add(MailLayout.PreviousRect(ox, oy));
            this.Add(MailLayout.NextRect(ox, oy));
        }
        else
        {
            this.Add(MailLayout.RecipientRect(ox, oy));
            this.Add(MailLayout.MessageRect(ox, oy));
            for (int i = 0; i < PlayerInventoryLayout.BagLimit; i++)
            {
                this.Add(MailLayout.BagRect(ox, oy, i));
            }

            for (int i = 0; i < MailLimits.MaxItems; i++)
            {
                this.Add(MailLayout.AttachedRect(ox, oy, i));
            }

            this.Add(MailLayout.GoldRect(ox, oy));
            this.Add(MailLayout.SendRect(ox, oy));
        }

        this.Add(MailLayout.CloseRect(ox, oy));
    }

    private void CollectAuction(IWorldSession world, int width, int height)
    {
        if (_state.Auction is not AuctionContents contents)
        {
            return;
        }

        (float ox, float oy) = AuctionLayout.Origin(width, height);
        for (int i = 0; i <= (int)AuctionTab.Claims; i++)
        {
            this.Add(AuctionLayout.TabRect(ox, oy, i));
        }

        switch (_state.AuctionView.Tab)
        {
            case AuctionTab.Search:
                this.Add(AuctionLayout.NameRect(ox, oy));
                this.Add(AuctionLayout.CategoryRect(ox, oy));
                this.Add(AuctionLayout.TierRect(ox, oy));
                this.Add(AuctionLayout.SortRect(ox, oy));
                for (int i = 0; i < contents.Found.Count && i < AuctionLimits.PageSize; i++)
                {
                    if (!contents.Found[i].Own)
                    {
                        this.Add(AuctionLayout.BuyRect(ox, oy, i));
                    }
                }

                this.Add(AuctionLayout.PreviousRect(ox, oy));
                this.Add(AuctionLayout.NextRect(ox, oy));
                break;
            case AuctionTab.Mine:
                for (int i = 0; i < contents.Mine.Count && i < AuctionLayout.MineRows; i++)
                {
                    this.Add(AuctionLayout.CancelRect(ox, oy, i));
                }

                // A click on a bag slot only chooses what to sell, so the slots take focus.
                Span<ItemSlot> bag = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
                world.CopyInventorySlots(bag);
                for (int i = 0; i < PlayerInventoryLayout.BagLimit; i++)
                {
                    if (!bag[i].IsEmpty)
                    {
                        this.Add(AuctionLayout.BagRect(ox, oy, i));
                    }
                }

                this.Add(AuctionLayout.PriceRect(ox, oy));
                this.Add(AuctionLayout.SellRect(ox, oy));
                break;
            case AuctionTab.Claims:
            default:
                for (int i = 0; i < contents.Claims.Count && i < AuctionLimits.MaxClaimsShown; i++)
                {
                    this.Add(AuctionLayout.ClaimButton(ox, oy, i));
                }

                break;
        }

        this.Add(AuctionLayout.CloseRect(ox, oy));
    }

    private void CollectGuildVault(int width, int height)
    {
        (float ox, float oy) = GuildVaultLayout.Origin(width, height);
        for (int i = 0; i < GuildVaultLayout.DonateButtons; i++)
        {
            this.Add(GuildVaultLayout.DonateRect(ox, oy, i));
        }

        this.Add(GuildVaultLayout.TabRect(ox, oy, 0));
        this.Add(GuildVaultLayout.TabRect(ox, oy, 1));
        this.Add(GuildVaultLayout.CloseRect(ox, oy));
    }

    private void CollectCodex(int width, int height)
    {
        CodexModalLayout layout = CodexModalLayout.Compute(width, height);
        this.Add(layout.TabBestiary);
        this.Add(layout.TabBiomes);
        this.Add(layout.TabCompendium);
        this.Add(layout.TabAchievements);
        switch (_state.Codex.ActiveTab)
        {
            case CodexModalTab.Bestiary:
                for (int i = 0; i < CodexModalLayout.BestiaryVisibleRows; i++)
                {
                    this.Add(layout.GetBestiaryRowRect(i));
                }

                break;
            case CodexModalTab.Compendium:
                for (int i = 0; i < CodexModalLayout.CompendiumColumns * CodexModalLayout.CompendiumVisibleRows; i++)
                {
                    this.Add(layout.GetCompendiumCellRect(i));
                }

                break;
            case CodexModalTab.Achievements:
                for (int i = 0; i < CodexAchievementsPage.Groups; i++)
                {
                    this.Add(layout.GetAchievementGroupRect(i));
                }

                for (int i = 0; i < CodexAchievementsPage.VisibleRows; i++)
                {
                    this.Add(layout.GetUseTitleRect(i));
                }

                this.Add(layout.GetNoTitleRect());
                break;
            case CodexModalTab.Biomes:
            default:
                break;
        }

        this.Add(layout.CloseButton);
    }

    private void CollectWorldMap(int width, int height)
    {
        WorldMapLayout layout = WorldMapLayout.Compute(width, height);
        this.Add(layout.BrowseModeButton);
        for (int i = 0; i < 5; i++)
        {
            this.Add(layout.GetPinToolButton(i));
        }

        this.Add(layout.CenterButton);
        this.Add(layout.ZoomOutButton);
        this.Add(layout.ZoomInButton);
        this.Add(layout.FilterMonstersButton);
        this.Add(layout.FilterLandmarksButton);
        this.Add(layout.FilterPinsButton);
        this.Add(layout.LegendButton);
        this.Add(layout.TrackButton);
        this.Add(layout.DeleteButton);
        this.Add(layout.CloseButton);
    }

    private void CollectSocial(int width, int height)
    {
        if (_state.Social.HasConfirmDialog)
        {
            SocialConfirmDialog.ComputeRects(width, height, out _, out _, out RectangleF confirm, out RectangleF cancel);
            this.Add(cancel);
            this.Add(confirm);
            return;
        }

        // Social lays its rows out from the snapshot, so it hands over what it drew last frame.
        IReadOnlyList<RectangleF> drawn = _social.Controls;
        for (int i = 0; i < drawn.Count; i++)
        {
            this.Add(drawn[i]);
        }

        if (drawn.Count == 0)
        {
            RectangleF window = SocialModalLayout.WindowRect(width, height);
            float scale = SocialModalLayout.Scale(width, height);
            this.Add(SocialModalLayout.CloseRect(window, scale));
            for (int i = 0; i < 4; i++)
            {
                this.Add(SocialModalLayout.TabRect(window, scale, i));
            }
        }
    }
}
