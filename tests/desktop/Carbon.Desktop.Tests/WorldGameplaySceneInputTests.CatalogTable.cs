// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Numerics;
using Carbon.Contracts.Common.Characters;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.Inventory;
using Carbon.Desktop.Hud.Inventory.Catalog;
using Carbon.Graphics.Windowing.Input;
using Carbon.Items.Containers;
using FluentAssertions;
using NSubstitute;
using Silk.NET.Input;

namespace Carbon.Desktop.Tests;

/// <summary>The creative catalog's presses: what each asks of the session and leaves in the window.</summary>
public sealed partial class WorldGameplaySceneInputTests
{
    /// <summary>What a catalog press lands on.</summary>
    public enum CatalogTarget
    {
        /// <summary>The search box.</summary>
        Search,
        /// <summary>The search box's clear button.</summary>
        Clear,
        /// <summary>The destroy slot.</summary>
        Trash,
        /// <summary>A category tab.</summary>
        Tab,
        /// <summary>The first item of the grid.</summary>
        Item,
        /// <summary>A hotbar slot of the window.</summary>
        Slot,
        /// <summary>The window where nothing is.</summary>
        Inside,
        /// <summary>Beside the window.</summary>
        Outside,
    }

    /// <summary>What the pointer carries at the press.</summary>
    public enum Carrying
    {
        /// <summary>Nothing.</summary>
        Nothing,
        /// <summary>A catalog item other than the first of the grid.</summary>
        Catalog,
        /// <summary>The first item of the grid.</summary>
        Same,
        /// <summary>A bag stack.</summary>
        Bag,
    }

    // press: 0 left, 1 shift and left, 2 right.
    internal string CatalogPress(CreativeCatalogCategory tab, CatalogTarget target, Carrying carrying, int press)
    {
        _session.Items.Returns(new Abstractions.Configuration.Synced.SyncedItemCatalog());
        _session.Foods.Returns(new Abstractions.Configuration.Synced.SyncedFoodCatalog());
        _session.LocalCharacterTraits.Returns(CharacterTraits.CreativeMode);
        _session.IsLocalPlayerCreative.Returns(true);
        _fake.Inventory[0] = new ItemSlot(160U, 5);
        _fake.Inventory[1] = new ItemSlot(160U, 3);
        this.Press(Key.E);
        _scene.HudRenderer!.PlayerWindow.IsOpen.Should().BeTrue();
        this.Hud.IsCreativeMode = true;
        CreativeCatalogState catalog = _scene.HudRenderer!.InventoryTab.Creative;
        catalog.ActiveCategory = tab;
        PlayerModalLayout layout = InventoryModalLayout.Compute(1280, 720, showCreativeCatalog: true);
        IReadOnlyList<Items.Definitions.ItemCatalogEntry> items = catalog.GetFilteredItems(_fake.Inner.Items.Rules.ItemCatalog);
        ushort first = items.Count > 0 ? (ushort)items[0].Id : (ushort)160;
        if (carrying == Carrying.Bag)
        {
            this.Click(MouseButton.Left, Centre(InventoryModalLayout.GetSlotRect(in layout, 1)));
            _scene.HudRenderer!.InventoryTab.CarriedSlot.Should().Be(1);
        }
        else if (carrying != Carrying.Nothing)
        {
            catalog.CarriedItemId = carrying == Carrying.Same ? first : (ushort)(first + 1);
            catalog.CarriedQuantity = 2;
        }

        Vector2 at = target switch
        {
            CatalogTarget.Search => Centre(CreativeCatalogLayout.GetSearchBoxRect(in layout)) - new Vector2(30f, 0f),
            CatalogTarget.Clear => Centre(CreativeCatalogLayout.GetClearSearchRect(in layout)),
            CatalogTarget.Trash => Centre(CreativeCatalogLayout.GetDestroySlotRect(in layout)),
            CatalogTarget.Tab => Centre(CreativeCatalogLayout.GetTabRect(in layout, (int)CreativeCatalogCategory.All, active: false)),
            CatalogTarget.Item => Centre(CreativeCatalogLayout.GetGridSlotRect(in layout, 0)),
            CatalogTarget.Slot => Centre(InventoryModalLayout.GetSlotRect(in layout, 0)),
            CatalogTarget.Inside => new Vector2(layout.Ox + 5f, layout.Oy + 5f),
            CatalogTarget.Outside => s_beside,
            _ => throw new ArgumentOutOfRangeException(nameof(target), target, null),
        };

        catalog.SearchInput.IsFocused = false;
        this.Move(at);
        this.Frame();
        _session.ClearReceivedCalls();
        _session.Bag.ClearReceivedCalls();
        _session.Building.ClearReceivedCalls();
        _fake.Inner.ClearReceivedCalls();
        bool[] keys = new bool[512];
        keys[(int)Key.ShiftLeft] = press == 1;
        _keyboard = new KeyboardSnapshot(keys, (bool[])keys.Clone());
        bool[] down = new bool[8];
        down[(int)(press == 2 ? MouseButton.Right : MouseButton.Left)] = true;
        _mouse = new MouseSnapshot(at, at, Vector2.Zero, down, new bool[8]);
        this.Frame();

        List<string> effects = [];
        foreach (NSubstitute.Core.ICall call in _session.ReceivedCalls().Concat(_session.Building.ReceivedCalls()).Concat(_session.Bag.ReceivedCalls()))
        {
            string name = call.GetMethodInfo().Name;
            if (name.StartsWith("Try", StringComparison.Ordinal) && !name.StartsWith("TryTake", StringComparison.Ordinal))
            {
                object?[] arguments = call.GetArguments();
                if (name is "TryCreativeAdd" or "TryCreativeSetSlot")
                {
                    ushort id = (ushort)arguments[0]!;
                    arguments[0] = id == first ? "first" : id == first + 1 ? "other" : id;
                }

                effects.Add($"{name}({string.Join(',', arguments)})");
            }
        }

        if (catalog.CarriedItemId != 0)
        {
            string id = catalog.CarriedItemId == first ? "first" : catalog.CarriedItemId == first + 1 ? "other" : "item";
            effects.Add(string.Create(CultureInfo.InvariantCulture, $"carry={id}x{catalog.CarriedQuantity}"));
        }

        if (_scene.HudRenderer!.InventoryTab.CarriedSlot >= 0)
        {
            effects.Add(string.Create(CultureInfo.InvariantCulture, $"bag={_scene.HudRenderer!.InventoryTab.CarriedSlot}"));
        }

        if (catalog.ActiveCategory != tab)
        {
            effects.Add($"tab={catalog.ActiveCategory}");
        }

        if (catalog.SearchInput.IsFocused)
        {
            effects.Add("search");
        }

        if (_scene.HudRenderer!.InventoryTab.Question.IsOpen)
        {
            effects.Add("dialog");
        }

        if (!_scene.HudRenderer!.PlayerWindow.IsOpen)
        {
            effects.Add("closed");
        }

        return string.Join(' ', effects);
    }
}
