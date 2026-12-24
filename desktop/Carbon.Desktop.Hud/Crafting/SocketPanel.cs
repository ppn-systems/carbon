// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using System.Numerics;
using Carbon.Contracts.Common;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Hud.Inventory;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Rendering;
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
/// The forge window's socket tab (ADR-093): the sockets of the selected piece with the gems of the bag, or the cut and
/// combine of a selected rough gem or gem. The fee is on the button before the player confirms; a disabled button says
/// why. Texts are rebuilt only when what they show changes.
/// </summary>
internal sealed class SocketPanel
{
    private readonly string[] _socketText = [string.Empty, string.Empty];
    private readonly string[] _countText = new string[Gem.MaxCode + 1];
    private readonly ItemSlot[] _slots = new ItemSlot[PlayerInventoryLayout.TotalCapacity];
    private int _socket;
    private Gem _gem;
    private ViewKey _key;
    private State _state;
    private string _name = string.Empty;
    private string _info = string.Empty;
    private string _hint = string.Empty;
    private string _button = string.Empty;
    private string _wallet = string.Empty;

    /// <summary>Gets how many sockets the piece shown has.</summary>
    public int SocketCount => _state.Sockets;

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
    public bool HandleClick(Vector2 mouse, float ox, float oy, IWorldReadModel world, int targetSlot, out SocketRequest request)
    {
        ArgumentNullException.ThrowIfNull(world);
        request = default;
        this.Refresh(world, world, targetSlot);
        for (int i = 0; i < _state.Sockets; i++)
        {
            if (SocketLayout.SocketRect(ox, oy, i).Contains(mouse))
            {
                _socket = i;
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
                    return true;
                }
            }
        }

        if (!ForgeAnvilLayout.GetForgeButtonRect(ox, oy).Contains(mouse))
        {
            return false;
        }

        if (_state.Enabled)
        {
            request = new SocketRequest(_state.Action, (ushort)targetSlot, (byte)_socket, (ushort)Math.Max(0, _state.GemSlot));
        }

        return true;
    }

    /// <summary>Draws the socket rows, gem cells and action button.</summary>
    public void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, IWorldInventoryView inventory, IWorldEconomyView economy, int targetSlot, float ox, float oy, Vector2? mouse, bool pointerDown)
    {
        this.Refresh(inventory, economy, targetSlot);
        UiSurface.DrawCard(spriteBatch, skin, ForgeAnvilLayout.GetStageRect(ox, oy));
        for (int i = 0; i < _state.Sockets; i++)
        {
            RectangleF row = SocketLayout.SocketRect(ox, oy, i);
            UiSurface.DrawSlot(spriteBatch, skin, in row, empty: !_state.Target.Sockets[i].IsValid, mouse is Vector2 m && row.Contains(m), i == _socket ? UiPalette.Ember : default);
        }

        if (_state.Sockets > 0)
        {
            for (byte code = 1; code <= Gem.MaxCode; code++)
            {
                RectangleF cell = SocketLayout.GemRect(ox, oy, new Gem(code));
                bool owned = _countText[code].Length > 0;
                UiSurface.DrawSlot(spriteBatch, skin, in cell, empty: !owned, mouse is Vector2 m && cell.Contains(m), _gem.Code == code ? UiPalette.Ember : default);
            }
        }

        if (targetSlot >= 0)
        {
            RectangleF action = ForgeAnvilLayout.GetForgeButtonRect(ox, oy);
            UiButton.Draw(spriteBatch, skin, in action, _state.Action == SocketAction.Remove ? UiButtonKind.Danger : UiButtonKind.Primary, UiButton.Resolve(in action, mouse, pointerDown, _state.Enabled));
        }
    }

    /// <summary>Draws the selected item and the gem icons.</summary>
    public void DrawGeometry(GeometryBatch batch, IVectorArtLibrary? art, int targetSlot, float ox, float oy)
    {
        if (art is null || targetSlot < 0)
        {
            return;
        }

        RectangleF stage = ForgeAnvilLayout.GetStageRect(ox, oy);
        if (art.TryGetItem(_state.Target.ItemId, out CompiledItemVectorArt? item))
        {
            VectorRigRenderer.DrawItemIcon(batch, item, new Vector2(stage.X + (stage.Width * 0.5f), stage.Y + (stage.Height * 0.5f)), 56f);
        }

        for (int i = 0; i < _state.Sockets; i++)
        {
            Gem set = _state.Target.Sockets[i];
            if (set.IsValid && art.TryGetItem(set.ItemId, out CompiledItemVectorArt? socketed))
            {
                RectangleF row = SocketLayout.SocketRect(ox, oy, i);
                VectorRigRenderer.DrawItemIcon(batch, socketed, new Vector2(row.X + 15f, row.Y + 13f), 20f);
            }
        }

        if (_state.Sockets == 0)
        {
            return;
        }

        for (byte code = 1; code <= Gem.MaxCode; code++)
        {
            Gem gem = new(code);
            if (art.TryGetItem(gem.ItemId, out CompiledItemVectorArt? icon))
            {
                RectangleF cell = SocketLayout.GemRect(ox, oy, gem);
                VectorRigRenderer.DrawItemIcon(batch, icon, new Vector2(cell.X + 18f, cell.Y + 15f), 22f, alpha: _countText[code].Length > 0 ? (byte)255 : (byte)60);
            }
        }
    }

    /// <summary>Draws the name, socket rows, gem counts, fee and the reason a button is off.</summary>
    public void DrawText(SpriteBatch spriteBatch, BitmapFont font, IWorldInventoryView inventory, IWorldEconomyView economy, int targetSlot, float ox, float oy, Vector2? mouse, bool pointerDown)
    {
        this.Refresh(inventory, economy, targetSlot);
        ColorRgba black = UiPalette.TextOutline;
        if (targetSlot < 0)
        {
            NineSliceUiSkin.DrawTruncatedOutlinedString(spriteBatch, font, _hint, new Vector2(ox + ForgeAnvilLayout.InfoX, oy + 106f), ForgeAnvilLayout.InfoWidth, UiPalette.TextMuted, black, UiMetrics.BodyScale);
            return;
        }

        NineSliceUiSkin.DrawTruncatedOutlinedString(spriteBatch, font, _name, new Vector2(ox + ForgeAnvilLayout.InfoX, oy + 80f), ForgeAnvilLayout.InfoWidth, UiPalette.TextPrimary, black, UiMetrics.TitleScale);
        NineSliceUiSkin.DrawTruncatedOutlinedString(spriteBatch, font, _info, new Vector2(ox + ForgeAnvilLayout.InfoX, oy + 112f), ForgeAnvilLayout.InfoWidth, UiPalette.TextMuted, black, UiMetrics.BodyScale);
        NineSliceUiSkin.DrawTruncatedOutlinedString(spriteBatch, font, _wallet, new Vector2(ox + ForgeAnvilLayout.InfoX, oy + 140f), ForgeAnvilLayout.InfoWidth, UiPalette.GoldText, black, UiMetrics.BodyScale);
        for (int i = 0; i < _state.Sockets; i++)
        {
            RectangleF row = SocketLayout.SocketRect(ox, oy, i);
            NineSliceUiSkin.DrawTruncatedOutlinedString(spriteBatch, font, _socketText[i], new Vector2(row.X + 30f, row.Y + 5f), row.Width - 36f, _state.Target.Sockets[i].IsValid ? UiPalette.TextPrimary : UiPalette.TextMuted, black, UiMetrics.BodyScale);
        }

        if (_state.Sockets > 0)
        {
            for (byte code = 1; code <= Gem.MaxCode; code++)
            {
                RectangleF cell = SocketLayout.GemRect(ox, oy, new Gem(code));
                if (_countText[code].Length > 0)
                {
                    spriteBatch.DrawOutlinedString(font, _countText[code], new Vector2(cell.X + 34f, cell.Y + 8f), UiPalette.TextPrimary, black, 1, UiMetrics.CaptionScale);
                }
            }
        }

        NineSliceUiSkin.DrawTruncatedOutlinedString(spriteBatch, font, _hint, new Vector2(ox + ForgeAnvilLayout.ColumnX, oy + 382f), ForgeAnvilLayout.ColumnW, _state.Enabled ? UiPalette.TextMuted : UiPalette.DangerText, black, UiMetrics.CaptionScale);
        RectangleF action = ForgeAnvilLayout.GetForgeButtonRect(ox, oy);
        UiButton.DrawLabel(spriteBatch, font, _button, in action, UiButton.Resolve(in action, mouse, pointerDown, _state.Enabled));
    }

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
            int owned = this.CountInBag(new Gem(code).ItemId);
            _countText[code] = owned > 0 ? owned.ToString(CultureInfo.InvariantCulture) : string.Empty;
        }

        _wallet = GameText.Format("enchanting.wallet", new TextArg("gold", gold.ToString("N0", CultureInfo.InvariantCulture)));
        _name = target.IsEmpty ? string.Empty : inventory.Items.GetDisplayName(target.ItemId);
        if (target.IsEmpty)
        {
            _info = string.Empty;
            _button = string.Empty;
            _hint = GameText.Get("forge.socket.none");
            _state = default;
            return;
        }

        SocketAction action;
        bool enabled;
        int gemSlot = -1;
        string hint;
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
                long fee = rules.Gems.GetRemoveGold(tier);
                _button = GameText.Format("forge.socket.remove", new TextArg("gold", fee));
                enabled = gold >= fee;
                hint = enabled ? GameText.Get("forge.socket.remove_hint") : GameText.Get("forge.not_enough_gold");
            }
            else
            {
                action = SocketAction.Insert;
                long fee = rules.Gems.GetInsertGold(tier);
                _button = GameText.Format("forge.socket.insert", new TextArg("gold", fee));
                gemSlot = _gem.IsValid ? this.FindInBag(_gem.ItemId) : -1;
                enabled = gemSlot >= 0 && gold >= fee;
                hint = gold < fee ? GameText.Get("forge.not_enough_gold")
                    : gemSlot < 0 ? GameText.Get("forge.socket.pick_gem")
                    : GameText.Format("tooltip.socket", new TextArg("gem", GemText.Name(_gem)), new TextArg("effect", GemText.Effect(rules, _gem, inWeapon)));
            }
        }
        else
        {
            Gem loose = Gem.FromItem(target.ItemId);
            int held = this.CountInBag(target.ItemId);
            if (loose.IsValid)
            {
                action = SocketAction.Combine;
                Gem next = Gem.Of(loose.Kind, loose.Level + 1);
                _info = GameText.Format("forge.socket.have", new TextArg("have", held), new TextArg("need", rules.Gems.CombineCount));
                _button = GameText.Format("forge.socket.combine", new TextArg("gem", GemText.Name(next)));
                enabled = held >= rules.Gems.CombineCount;
                hint = GameText.Get(enabled ? "forge.socket.free" : "forge.socket.need_gems");
            }
            else
            {
                action = SocketAction.Cut;
                _info = GameText.Format("forge.socket.rough", new TextArg("count", held));
                _button = GameText.Get("forge.socket.cut");
                enabled = true;
                hint = GameText.Get("forge.socket.cut_hint");
            }
        }

        if (!nearForge)
        {
            enabled = false;
            hint = GameText.Get("forge.station_missing");
        }

        _hint = hint;
        _state = new State(target, sockets, action, enabled, gemSlot);
    }

    private int CountInBag(uint itemId)
    {
        int total = 0;
        for (int i = 0; i < PlayerInventoryLayout.BagLimit; i++)
        {
            total += !_slots[i].IsEmpty && _slots[i].ItemId == itemId ? _slots[i].Quantity : 0;
        }

        return total;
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
