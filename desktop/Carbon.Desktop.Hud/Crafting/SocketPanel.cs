// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Hud.ItemCells;
using Carbon.Desktop.Ui.Controls;
using System;
using System.Numerics;
using Carbon.Contracts.Common;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Hud.Inventory;
using Carbon.Desktop.Hud.Windows;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Items;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Items.Sockets;

namespace Carbon.Desktop.Hud.Crafting;

/// <summary>
/// The forge window's gem tab (ADR-093): the sockets of the selected piece with the gems of the bag, or the cut and
/// combine of a selected rough gem or gem. The fee is on the button before the player confirms; a disabled button says
/// why beside it. Texts are rebuilt only when what they show changes.
/// </summary>
internal sealed class SocketPanel
{
    private readonly string[] _socketText = [string.Empty, string.Empty];
    private readonly int[] _owned = new int[Gem.MaxCode + 1];
    private readonly ItemSlot[] _slots = new ItemSlot[PlayerInventoryLayout.TotalCapacity];
    private readonly UiChangeGuard<SocketAction> _guard = new();
    private int _socket;
    private Gem _gem;
    private ViewKey _key;
    private State _state;
    private string _name = string.Empty;
    private string _info = string.Empty;
    private string _effect = string.Empty;
    private string _reason = string.Empty;
    private string _button = string.Empty;
    private long _price;

    /// <summary>Adds the socket and gem cells, and the button when it can act.</summary>
    public void CollectFocus(HudFocusTargets targets, IWorldReadModel world, int targetSlot, float ox, float oy)
    {
        ArgumentNullException.ThrowIfNull(targets);
        bool acts = this.CanAct(world, world, targetSlot);
        for (int i = 0; i < _state.Sockets; i++)
        {
            targets.Add(SocketLayout.SocketRect(ox, oy, i));
        }

        for (byte code = 1; _state.Sockets > 0 && code <= Gem.MaxCode; code++)
        {
            targets.Add(SocketLayout.GemRect(ox, oy, new Gem(code)));
        }

        if (acts)
        {
            targets.Add(ForgeAnvilLayout.GetForgeButtonRect(ox, oy));
        }
    }

    /// <summary>Takes what the action button means at <paramref name="now"/>, in the window's seconds.</summary>
    public void Observe(IWorldInventoryView inventory, IWorldEconomyView economy, int targetSlot, double now)
    {
        this.Refresh(inventory, economy, targetSlot);
        _guard.Show(_state.Action, now);
    }

    /// <summary>Takes a change of the button the player made: another piece, another tab, a new opening.</summary>
    public void Forget() => _guard.Forget();

    /// <summary>Gets whether the action button is drawn enabled for the piece in <paramref name="targetSlot"/>.</summary>
    internal bool CanAct(IWorldInventoryView inventory, IWorldEconomyView economy, int targetSlot)
    {
        this.Refresh(inventory, economy, targetSlot);
        return targetSlot >= 0 && _state.Enabled;
    }

    /// <summary>
    /// Handles a click in the detail column. A socket or gem pick is consumed; the action button fills
    /// <paramref name="request"/> when the action can run.
    /// </summary>
    public bool HandleClick(Vector2 mouse, float ox, float oy, IWorldReadModel world, int targetSlot, double now, out SocketRequest request)
    {
        ArgumentNullException.ThrowIfNull(world);
        request = default;
        this.Refresh(world, world, targetSlot);
        for (int i = 0; i < _state.Sockets; i++)
        {
            if (SocketLayout.SocketRect(ox, oy, i).Contains(mouse))
            {
                _socket = i;
                _guard.Forget();
                return true;
            }
        }

        if (_state.Sockets > 0)
        {
            for (byte code = 1; code <= Gem.MaxCode; code++)
            {
                if (SocketLayout.GemRect(ox, oy, new Gem(code)).Contains(mouse))
                {
                    _gem = new Gem(code);
                    _guard.Forget();
                    return true;
                }
            }
        }

        if (!ForgeAnvilLayout.GetForgeButtonRect(ox, oy).Contains(mouse))
        {
            return false;
        }

        // Set and remove are one button: a double click must not undo, and pay for, what its first half did.
        if (_guard.Takes(_state.Action, now) && _state.Enabled)
        {
            request = new SocketRequest(_state.Action, (ushort)targetSlot, (byte)_socket, (ushort)Math.Max(0, _state.GemSlot));
        }

        return true;
    }

    /// <summary>Draws the stage, the socket and gem cells and the action button.</summary>
    public void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, IWorldInventoryView inventory, IWorldEconomyView economy, int targetSlot, float ox, float oy, Vector2? mouse, bool pointerDown)
    {
        ArgumentNullException.ThrowIfNull(inventory);
        this.Refresh(inventory, economy, targetSlot);
        UiSurface.DrawCard(spriteBatch, skin, ForgeAnvilLayout.GetStageRect(ox, oy));
        for (int i = 0; i < _state.Sockets; i++)
        {
            RectangleF cell = SocketLayout.SocketRect(ox, oy, i);
            ItemCell.Draw(spriteBatch, skin, in cell, this.SocketState(inventory.Items.Rules, i) with { Hover = mouse is { } m && cell.Contains(m), Chosen = i == _socket });
        }

        if (_state.Sockets > 0)
        {
            for (byte code = 1; code <= Gem.MaxCode; code++)
            {
                RectangleF cell = SocketLayout.GemRect(ox, oy, new Gem(code));
                ItemCell.Draw(spriteBatch, skin, in cell, this.GemState(inventory.Items.Rules, code) with { Hover = mouse is { } m && cell.Contains(m), Chosen = _gem.Code == code });
            }
        }

        if (targetSlot >= 0)
        {
            RectangleF action = ForgeAnvilLayout.GetForgeButtonRect(ox, oy);
            UiButton.Draw(spriteBatch, skin, in action, _state.Action == SocketAction.Remove ? UiButtonKind.Danger : UiButtonKind.Primary, UiButton.Resolve(in action, mouse, pointerDown, _state.Enabled));
        }
    }

    /// <summary>Draws the piece on the stage and the gem icons.</summary>
    public void DrawGeometry(GeometryBatch batch, IWorldInventoryView inventory, IVectorArtLibrary? art, int targetSlot, float ox, float oy, float time, GraphicsQuality quality)
    {
        ArgumentNullException.ThrowIfNull(inventory);
        if (targetSlot < 0)
        {
            return;
        }

        ItemRules rules = inventory.Items.Rules;
        RectangleF stage = ForgeAnvilLayout.GetStageRect(ox, oy);
        if (art is not null && art.TryGetItem(_state.Target.ItemId, out CompiledItemVectorArt? item))
        {
            GearIcon.Draw(batch, item, ForgeAnvilLayout.Center(in stage), 56f, _state.Target.UpgradeLevel, rules.Enchantments.GetGlow(_state.Target.Enchantments), time, quality);
        }

        for (int i = 0; i < _state.Sockets; i++)
        {
            ItemCell.DrawIcon(batch, art, SocketLayout.SocketRect(ox, oy, i), this.SocketState(inventory.Items.Rules, i), time, quality);
        }

        for (byte code = 1; _state.Sockets > 0 && code <= Gem.MaxCode; code++)
        {
            ItemCell.DrawIcon(batch, art, SocketLayout.GemRect(ox, oy, new Gem(code)), this.GemState(inventory.Items.Rules, code), time, quality);
        }
    }

    /// <summary>Writes the gems' amounts, which have a font of their own: the window writes them before its words.</summary>
    public void DrawCellText(SpriteBatch spriteBatch, NineSliceUiSkin skin, GameFontSet fonts, IWorldInventoryView inventory, float ox, float oy)
    {
        ArgumentNullException.ThrowIfNull(inventory);
        for (byte code = 1; _state.Sockets > 0 && code <= Gem.MaxCode; code++)
        {
            ItemCell.DrawText(spriteBatch, skin, fonts, SocketLayout.GemRect(ox, oy, new Gem(code)), this.GemState(inventory.Items.Rules, code));
        }
    }

    /// <summary>Draws the name, what each socket holds, the gem counts, what the choice does and why the button is off.</summary>
    public void DrawText(
        SpriteBatch spriteBatch,
        UiGlyphQueue signs,
        NineSliceUiSkin skin,
        GameFontSet fonts,
        IWorldInventoryView inventory,
        IWorldEconomyView economy,
        int targetSlot,
        float ox,
        float oy,
        Vector2? mouse,
        bool pointerDown)
    {
        ArgumentNullException.ThrowIfNull(fonts);
        ArgumentNullException.ThrowIfNull(inventory);
        this.Refresh(inventory, economy, targetSlot);
        BitmapFont font = fonts.Ui;
        float top = ForgeAnvilLayout.GetStageRect(ox, oy).Y;
        RectangleF name = new(ox + ForgeAnvilLayout.InfoX, top, ForgeAnvilLayout.InfoWidth, 40f);
        if (targetSlot < 0)
        {
            _ = TwoLineText.Draw(spriteBatch, font, _reason, name, UiPalette.TextMuted, scale: UiMetrics.BodyScale);
            return;
        }

        _ = TwoLineText.Draw(spriteBatch, font, _name, name, UiPalette.TextPrimary, scale: UiMetrics.BodyScale);
        _ = TwoLineText.Draw(spriteBatch, font, _info, name with { Y = top + 46f }, UiPalette.TextWarm, scale: UiMetrics.BodyScale);
        for (int i = 0; i < _state.Sockets; i++)
        {
            _ = TwoLineText.Draw(
                spriteBatch,
                font,
                _socketText[i],
                SocketLayout.SocketWordRect(ox, oy, i),
                _state.Target.Sockets[i].IsValid ? UiPalette.TextPrimary : UiPalette.TextMuted);
        }

        _ = TwoLineText.Draw(spriteBatch, font, _effect, SocketLayout.EffectRect(ox, oy), UiPalette.TextPrimary, scale: UiMetrics.BodyScale);
        if (!_state.Enabled)
        {
            _ = TwoLineText.Draw(spriteBatch, font, _reason, ForgeAnvilLayout.GetReasonRect(ox, oy), UiPalette.DangerText, centered: true);
        }

        RectangleF action = ForgeAnvilLayout.GetForgeButtonRect(ox, oy);
        PriceLabel.Draw(
            spriteBatch,
            signs,
            skin,
            font,
            _button,
            _price,
            economy.LocalPlayerGold >= _price,
            in action,
            UiButton.Resolve(in action, mouse, pointerDown, _state.Enabled));
    }

    /// <summary>Gets the gem under <paramref name="mouse"/>, in a socket or in the bag, for its card.</summary>
    public bool TryGetHovered(Vector2 mouse, float ox, float oy, out uint itemId, out RectangleF anchor)
    {
        for (int i = 0; i < _state.Sockets; i++)
        {
            anchor = SocketLayout.SocketRect(ox, oy, i);
            if (anchor.Contains(mouse) && _state.Target.Sockets[i].IsValid)
            {
                itemId = _state.Target.Sockets[i].ItemId;
                return true;
            }
        }

        for (byte code = 1; _state.Sockets > 0 && code <= Gem.MaxCode; code++)
        {
            anchor = SocketLayout.GemRect(ox, oy, new Gem(code));
            if (anchor.Contains(mouse))
            {
                itemId = new Gem(code).ItemId;
                return true;
            }
        }

        itemId = 0U;
        anchor = default;
        return false;
    }

    private ItemCellState SocketState(ItemRules rules, int index)
    {
        Gem set = _state.Target.Sockets[index];
        return set.IsValid ? ItemCellState.OfStack(rules, set.ItemId) : new ItemCellState { Empty = true };
    }

    private ItemCellState GemState(ItemRules rules, byte code) =>
        ItemCellState.OfStack(rules, new Gem(code).ItemId, _owned[code]) with { Refused = _owned[code] == 0 };

    // Rebuilds what the tab shows and can do when the item, the pick, the bag, the gold or the language changed.
    private void Refresh(IWorldInventoryView inventory, IWorldEconomyView economy, int targetSlot)
    {
        inventory.CopyInventorySlots(_slots);
        ItemRules rules = inventory.Items.Rules;
        ItemSlot target = targetSlot >= 0 && targetSlot < _slots.Length ? _slots[targetSlot] : ItemSlot.Empty;
        HashCode bag = default;
        for (int i = 0; i < PlayerInventoryLayout.BagLimit; i++)
        {
            bag.Add(_slots[i].ItemId);
            bag.Add(_slots[i].Quantity);
        }

        ViewKey key = new(targetSlot, target, _socket, _gem, bag.ToHashCode(), economy.LocalPlayerGold, economy.IsNearForgeStation(), GameText.Current.Version, rules);
        if (key == _key)
        {
            return;
        }

        _key = key;
        this.Build(rules, inventory, in target, economy.LocalPlayerGold, key.NearForge);
    }

    private void Build(ItemRules rules, IWorldInventoryView inventory, in ItemSlot target, long gold, bool nearForge)
    {
        int sockets = target.IsEmpty ? 0 : rules.Gems.GetSocketCount(target.ItemId);
        _socket = Math.Clamp(_socket, 0, Math.Max(0, sockets - 1));
        for (byte code = 1; code <= Gem.MaxCode; code++)
        {
            _owned[code] = InventoryContainer.CountItem(_slots.AsSpan(0, PlayerInventoryLayout.BagLimit), new Gem(code).ItemId);
        }

        _price = 0;
        _effect = string.Empty;
        _name = target.IsEmpty ? string.Empty : inventory.Items.GetDisplayName(target.ItemId);
        if (target.IsEmpty)
        {
            _info = string.Empty;
            _button = string.Empty;
            _reason = GameText.Get("forge.socket.none");
            _state = default;
            return;
        }

        SocketAction action;
        bool enabled;
        int gemSlot = -1;
        string reason = string.Empty;
        if (sockets > 0)
        {
            bool inWeapon = rules.Items.TryGet(target.ItemId, out ItemArchetype? def) && def.Category == ItemCategory.Weapon;
            _info = GameText.Format("forge.socket.count", new TextArg("count", sockets));
            for (int i = 0; i < sockets; i++)
            {
                Gem set = target.Sockets[i];
                _socketText[i] = set.IsValid
                    ? GameText.Format("tooltip.socket", new TextArg("gem", GemText.Name(set)), new TextArg("effect", GemText.Effect(rules, set, inWeapon)))
                    : GameText.Get("tooltip.socket_empty");
            }

            int tier = rules.GetItemTier(target.ItemId);
            if (target.Sockets[_socket].IsValid)
            {
                action = SocketAction.Remove;
                _price = rules.Gems.GetRemoveGold(tier);
                _button = GameText.Get("forge.socket.remove");
                _effect = GameText.Get("forge.socket.remove_hint");
                enabled = gold >= _price;
                reason = enabled ? string.Empty : GameText.Get("forge.not_enough_gold");
            }
            else
            {
                action = SocketAction.Insert;
                _price = rules.Gems.GetInsertGold(tier);
                _button = GameText.Get("forge.socket.insert");
                gemSlot = _gem.IsValid ? this.FindInBag(_gem.ItemId) : -1;
                enabled = gemSlot >= 0 && gold >= _price;
                reason = gold < _price ? GameText.Get("forge.not_enough_gold")
                    : gemSlot < 0 ? GameText.Get("forge.socket.pick_gem")
                    : string.Empty;

                // What the chosen gem will do in this very piece stands in full before anything is paid.
                _effect = gemSlot < 0
                    ? string.Empty
                    : GameText.Format("tooltip.socket", new TextArg("gem", GemText.Name(_gem)), new TextArg("effect", GemText.Effect(rules, _gem, inWeapon)));
            }
        }
        else
        {
            Gem loose = Gem.FromItem(target.ItemId);
            int held = InventoryContainer.CountItem(_slots.AsSpan(0, PlayerInventoryLayout.BagLimit), target.ItemId);
            if (loose.IsValid)
            {
                action = SocketAction.Combine;
                Gem next = Gem.Of(loose.Kind, loose.Level + 1);
                _info = GameText.Format("forge.socket.have", new TextArg("have", held), new TextArg("need", rules.Gems.CombineCount));
                _button = GameText.Get("forge.socket.combine");
                _effect = GameText.Format("forge.socket.combine_into", new TextArg("gem", GemText.Name(next)));
                enabled = held >= rules.Gems.CombineCount;
                reason = enabled ? string.Empty : GameText.Get("forge.socket.need_gems");
            }
            else
            {
                action = SocketAction.Cut;
                _info = GameText.Format("forge.socket.rough", new TextArg("count", held));
                _button = GameText.Get("forge.socket.cut");
                _effect = GameText.Get("forge.socket.cut_hint");
                enabled = true;
            }
        }

        if (!nearForge)
        {
            enabled = false;
            reason = GameText.Get("forge.station_missing");
        }

        _reason = reason;
        _state = new State(target, sockets, action, enabled, gemSlot);
    }

    private int FindInBag(uint itemId)
    {
        for (int i = 0; i < PlayerInventoryLayout.BagLimit; i++)
        {
            if (!_slots[i].IsEmpty && _slots[i].ItemId == itemId)
            {
                return i;
            }
        }

        return -1;
    }

    private readonly record struct State(ItemSlot Target, int Sockets, SocketAction Action, bool Enabled, int GemSlot);

    private readonly record struct ViewKey(int Slot, ItemSlot Target, int Socket, Gem Gem, int Bag, long Gold, bool NearForge, int Language, ItemRules? Rules);
}
