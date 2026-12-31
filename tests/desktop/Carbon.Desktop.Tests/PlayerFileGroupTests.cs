// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using Carbon.Desktop.Abstractions.Configuration.Profiles;
using Carbon.Desktop.Abstractions.Configuration.Settings;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The rules of each group of the settings and hero's file.</summary>
public sealed class PlayerFileGroupTests
{
    [Theory]
    [InlineData("master_volume", "250", "100")]
    [InlineData("music_volume", "-4", "0")]
    [InlineData("sfx_volume", "35", "35")]
    [InlineData("ambience_volume", "101", "100")]
    [InlineData("ui_volume", "-1", "0")]
    [InlineData("music", "False", "false")]
    [InlineData("mute_all", "true", "true")]
    [InlineData("mute_when_unfocused", "false", "false")]
    [InlineData("combat_music", "false", "false")]
    [InlineData("device", " Speakers ", "Speakers")]
    public void Audio_AValueReadIsKeptValid(string name, string value, string written) => Read(new AudioSettings(), name, value).Should().Be(written);

    [Theory]
    [InlineData("show_minimap", "false", "false")]
    [InlineData("show_combat_numbers", "false", "false")]
    [InlineData("show_realm_titles", "false", "false")]
    [InlineData("screen_shake", "false", "false")]
    [InlineData("reduce_flashes", "true", "true")]
    [InlineData("reduce_motion", "true", "true")]
    [InlineData("camera_zoom", "9", "2")]
    [InlineData("camera_zoom", "-1", "0")]
    [InlineData("quality", "LOW", "low")]
    [InlineData("quality", "auto", "auto")]
    [InlineData("pixel_art", "false", "false")]
    [InlineData("pixel_scale", "4", "4")]
    [InlineData("ui_scale", "1.25", "1.25")]
    public void Display_AValueReadIsKeptValid(string name, string value, string written) => Read(new DisplaySettings(), name, value).Should().Be(written);

    [Theory]
    [InlineData("name", "kestrel", "kestrel")]
    [InlineData("race_id", "4", "4")]
    [InlineData("body_type", "1", "1")]
    [InlineData("appearance_options", "1, 2,3", "1,2,3")]
    public void Hero_AValueReadIsKept(string name, string value, string written) => Read(new HeroProfile(), name, value).Should().Be(written);

    [Theory]
    [InlineData("name", "a")]
    [InlineData("race_id", "0")]
    [InlineData("body_type", "300")]
    [InlineData("appearance_options", "1,x")]
    [InlineData("unknown", "1")]
    public void Hero_AValueThatCannotBeUsed_IsRefused(string name, string value) => new HeroProfile().TryRead(name, value).Should().BeFalse();

    [Fact]
    public void Hero_AnUnusableName_IsTheDefaultName()
    {
        HeroProfile hero = new() { Name = "no spaces here!" };

        hero.Name.Should().Be(HeroProfile.DefaultName);
    }

    [Fact]
    public void Display_EveryChoiceComesRoundAgain()
    {
        DisplaySettings display = new() { GraphicsQuality = null };

        display.CycleGraphicsQuality();
        display.GraphicsQuality.Should().Be(GraphicsQuality.Low);
        display.CycleCameraZoom();
        display.CameraZoomPreset.Should().Be(0);
    }

    [Fact]
    public void Audio_TheDevicesComeRoundToTheSystemDefault()
    {
        AudioSettings audio = new() { AudioDevice = "gone" };

        audio.CycleDevice(["a", "b"]);
        audio.AudioDevice.Should().BeEmpty("a device that left gives way to the default");
        audio.CycleDevice(["a", "b"]);
        audio.AudioDevice.Should().Be("a");
    }

    [Fact]
    public void Every_Group_ReadsBackWhatItWrote()
    {
        string path = Path.Combine(Path.GetTempPath(), $"carbon-groups-{Guid.NewGuid():N}.ini");
        try
        {
            HeroStore written = new(path);
            Guid character = Guid.NewGuid();
            written.Favorites.Set(character, [1U, 2U]);
            written.Trainings.Set(character, new PendingTraining(3, 2));
            written.Save(written.Favorites, character);
            written.Save(written.Trainings, character);

            HeroStore read = new(path);

            read.Favorites.TryGet(character, out HashSet<uint>? favorites).Should().BeTrue();
            favorites.Should().BeEquivalentTo([1U, 2U]);
            read.Trainings.TryGet(character, out PendingTraining training).Should().BeTrue();
            training.Should().Be(new PendingTraining(3, 2));
        }
        finally
        {
            File.Delete(path);
        }
    }

    // The value a group writes for a name after reading it.
    private static string? Read(IPlayerFileGroup group, string name, string value)
    {
        group.TryRead(name, value).Should().BeTrue();
        foreach ((string written, string text) in group.Entries())
        {
            if (written == name)
            {
                return text;
            }
        }

        return null;
    }
}
