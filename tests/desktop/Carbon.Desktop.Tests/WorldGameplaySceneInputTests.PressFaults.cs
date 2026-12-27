// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Items.Creative;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Items.Definitions;
using Carbon.Maps.Props;
using FluentAssertions;
using NSubstitute;
using Silk.NET.Input;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Three presses that did the wrong thing (prompt 267).</summary>
public sealed partial class WorldGameplaySceneInputTests
{
    [Theory]
    [InlineData(MapPropKind.OakTree, "wood_log")]
    [InlineData(MapPropKind.Boulder, "stone_chunk")]
    [InlineData(MapPropKind.MushroomCluster, "wild_mushroom")]
    public void CreativePick_OfAProp_TakesWhatItYields(MapPropKind kind, string code)
    {
        SyncedItemCatalog items = new();
        items.Rules.ItemCatalog.TryGetByCode(code, out ItemCatalogEntry? expected).Should().BeTrue();
        _session.Items.Returns(items);
        _session.IsLocalPlayerCreative.Returns(true);
        Vector2 prop = this.FindProp(kind);
        _session.LocalPlayerInterpolatedPosition.Returns(prop + new Vector2(0f, 64f));
        for (int frame = 0; frame < 600; frame++)
        {
            this.Frame();
        }

        this.Click(MouseButton.Middle, _camera.WorldToScreen(prop));

        _session.Bag.Received(1).TryCreativeSpawnItem((ushort)expected!.Id, 1, 0, CreativeInventoryOp.SetSlot);
    }

    [Theory]
    [InlineData(PressOn.Palette)]
    [InlineData(PressOn.SkillBar)]
    [InlineData(PressOn.Status)]
    [InlineData(PressOn.Radar)]
    public void RightPress_OnTheHud_PullsDownNothingBehindIt(PressOn widget) =>
        this.PressAndRead(widget, By.Right).Should().BeEmpty();

    [Fact]
    public void Click_OnATradingSmithWhoIsATalkGoal_Talks() =>
        this.PressAndRead(PressOn.TalkGoalTrader, By.Left).Should().Be("quests=True");

    // The centre of the nearest tile of the kind around the spawn.
    private Vector2 FindProp(MapPropKind kind)
    {
        float size = _world.TileSize;
        (int spawnX, int spawnY) = ((int)MathF.Floor(_player.X / size), (int)MathF.Floor(_player.Y / size));
        for (int radius = 0; radius < 600; radius++)
        {
            for (int dy = -radius; dy <= radius; dy++)
            {
                int stride = Math.Abs(dy) == radius ? 1 : Math.Max(1, 2 * radius);
                for (int dx = -radius; dx <= radius; dx += stride)
                {
                    if (_world.Props.TryGetPropAt(spawnX + dx, spawnY + dy, out MapProp prop) && prop.Type == kind &&
                        !prop.Destructibility.IsDestroyed && !_world.Buildings.TryGetStructure(spawnX + dx, spawnY + dy, out _))
                    {
                        return new Vector2((spawnX + dx + 0.5f) * size, (spawnY + dy + 0.5f) * size);
                    }
                }
            }
        }

        throw new InvalidOperationException($"no {kind} near the spawn");
    }
}
