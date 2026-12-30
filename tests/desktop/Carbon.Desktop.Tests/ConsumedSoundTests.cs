// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using System.Threading.Tasks;
using Carbon.Desktop.Audio;
using Carbon.Desktop.Audio.Tracking;
using Carbon.Desktop.Gameplay.Audio;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>A potion is heard as a drink, a meal as a meal, and a scroll or a map as neither.</summary>
[Collection(LiveHostGroup.Name)]
public sealed class ConsumedSoundTests
{
    [Theory]
    [InlineData("ember_tonic", ConsumedSound.Drink)]
    [InlineData("dungeon_ward_elixir", ConsumedSound.Drink)]
    [InlineData("silk_bandage", ConsumedSound.Drink)] // tagged potion
    [InlineData("bread", ConsumedSound.Meal)]
    [InlineData("scroll_whirlwind", ConsumedSound.Silent)]
    [InlineData("war_horn", ConsumedSound.Silent)]
    [InlineData("titan_horn", ConsumedSound.Horn)]
    [InlineData("old_treasure_map", ConsumedSound.Silent)]
    public async Task Read_WhileTheItemIsUsed_SaysHowItSounds(string code, ConsumedSound expected)
    {
        ItemRules.LoadShippedDefaults().ItemCatalog.TryGetByCode(code, out ItemCatalogEntry? item).Should().BeTrue();
        LiveHero hero = await LiveHero.EnterAsync(bag => bag.SetSlot(0, new ItemSlot(item!.Id, 1))).ConfigureAwait(true);
        await using (hero.ConfigureAwait(true))
        {
            _ = hero.Client.TryTriggerPrimaryAction(hero.Client.LocalPlayerInterpolatedPosition + new Vector2(32f, 0f));
            hero.Client.Pose.Action.EquippedItemId.Should().Be(item!.Id, "the use is played");

            WorldSoundFrame frame = new WorldSoundProbe().Read(hero.Client, new HudUiState(), Vector2.Zero, false, 0f);

            frame.Stance.Consumed.Should().Be(expected);
        }
    }
}
