// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.Inventory;
using Carbon.Desktop.Hud.Windows.PlayerTabs;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>
/// The bag the records of the inventory window are taken over (prompt 268): its items, its hero and its viewports, with
/// every key said as itself.
/// </summary>
[Collection("GameText")]
public abstract class BagRecordTestBase : IDisposable
{
    protected static readonly (int Width, int Height)[] Views = [(1280, 720), (1920, 1080)];

    private readonly ILocalizer _previous = GameText.Current;

    protected BagRecordTestBase()
    {
        GameText.Current = new KeyLocalizer();
        ItemSlot[] bag = this.Stage.World.Inventory;
        bag[0] = new ItemSlot(StarterGameCatalog.IronSword, 1, Durability: 60f, Enchantments: default);
        bag[9] = new ItemSlot(StarterGameCatalog.IronSword, 1, Durability: 12f);
        bag[10] = new ItemSlot(1, 57);
        bag[14] = new ItemSlot(2, 9);
        bag[PlayerInventoryLayout.ChestSlot] = new ItemSlot(StarterGameCatalog.IronSword, 1, Durability: 30f);
        this.Stage.World.Inner.ActiveCharacterName.Returns("Lan");
        this.Stage.World.Inner.LocalPlayerPotential.Returns(250UL);
        this.Stage.World.Inner.LocalPlayerGold.Returns(1234L);
        _ = this.Stage.State.Marks.ToggleFavorite(1);
        this.Stage.Hud.PlayerWindow.ActiveTab = PlayerModalTab.Inventory;
    }

    private protected WindowRecordStage Stage { get; } = new();

    private protected InventoryTab Tab => this.Stage.Hud.InventoryTab;

    public void Dispose()
    {
        this.Dispose(true);
        GC.SuppressFinalize(this);
    }

    /// <summary>Gives the language back and lets go of the stage.</summary>
    protected virtual void Dispose(bool disposing)
    {
        if (disposing)
        {
            GameText.Current = _previous;
            this.Stage.Dispose();
        }
    }

    private protected void Creative(bool creative)
    {
        this.Stage.State.IsCreativeMode = creative;
        this.Stage.World.Inner.IsLocalPlayerCreative.Returns(creative);
    }

    private protected static IEnumerable<(string Name, Vector2 Point)> Points(in PlayerModalLayout layout) =>
    [
        ("bag item", WindowRecordStage.Middle(InventoryModalLayout.GetSlotRect(in layout, 9))),
        ("favourite", WindowRecordStage.Middle(InventoryModalLayout.GetSlotRect(in layout, 10))),
        ("hotbar item", WindowRecordStage.Middle(InventoryModalLayout.GetSlotRect(in layout, 0))),
        ("empty cell", WindowRecordStage.Middle(InventoryModalLayout.GetSlotRect(in layout, 20))),
        ("worn item", WindowRecordStage.Middle(InventoryModalLayout.GetSlotRect(in layout, PlayerInventoryLayout.ChestSlot))),
        ("empty helmet", WindowRecordStage.Middle(InventoryModalLayout.GetSlotRect(in layout, PlayerInventoryLayout.HeadSlot))),
        ("potentials", WindowRecordStage.Middle(InventoryModalLayout.GetCharacterDetailsButtonRect(in layout))),
        ("skills", WindowRecordStage.Middle(InventoryModalLayout.GetSkillsButtonRect(in layout))),
        ("sort", WindowRecordStage.Middle(InventoryModalLayout.GetSortButtonRect(in layout))),
        ("quick stack", WindowRecordStage.Middle(InventoryModalLayout.GetQuickStackButtonRect(in layout))),
        ("figure", WindowRecordStage.Middle(InventoryModalLayout.GetPaperDollRect(in layout))),
        ("summary", WindowRecordStage.Middle(InventoryModalLayout.GetSummaryCardRect(in layout))),
        ("close", new Vector2(layout.Ox + layout.PanelW - 16f, layout.Oy + 16f)),
    ];
}
