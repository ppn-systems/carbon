// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using Carbon.App.Abstractions.Audio;
using Carbon.App.Abstractions.World.Combat;
using Carbon.App.Audio.Creatures;
using Carbon.App.Audio.Playback;
using Carbon.App.Audio.Tracking;
using Carbon.Contracts.Common.Worlds;
using Carbon.Contracts.Entities.Attacks;
using Carbon.Contracts.Maps.Building;
using Carbon.Graphics.Audio.Catalog;
using Carbon.Maps.Biomes;
using Carbon.Maps.Data;
using Carbon.Maps.Hydrology;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The catalogue and the client agree both ways: every cue asked for ships, and every cue shipped is asked for.</summary>
public sealed partial class CueCatalogueTests
{
    [Theory]
    [InlineData(BiomeKind.GlowcapForest, "step_grass")]
    [InlineData(BiomeKind.SunlessShore, "step_sand")]
    [InlineData(BiomeKind.CrystalForest, "step_stone")]
    [InlineData(BiomeKind.SeaOfFire, "step_stone")]
    public void EveryRegionBelow_HasTheStepOfItsFloor(BiomeKind region, string cue) =>
        WorldSoundCues.StepCue(region, StructureKind.None, SwimState.Walking).Should().Be(cue);

    [Fact]
    public void Catalogue_AndClient_NameTheSameCues()
    {
        HashSet<string> shipped = Shipped().Select(cue => cue.Id).ToHashSet(StringComparer.Ordinal);

        (IReadOnlyList<string> missing, IReadOnlyList<string> unused) = Compare(shipped, Asked());

        missing.Should().BeEmpty("every cue the client asks for is in audio.json");
        unused.Should().BeEmpty("every cue of audio.json has somebody who asks for it");
    }

    [Fact]
    public void Compare_ACueWithoutAUserAndAUserWithoutACue_AreBothFound()
    {
        (IReadOnlyList<string> missing, IReadOnlyList<string> unused) = Compare(["ui_click", "nobody_asks"], ["ui_click", "not_shipped"]);

        missing.Should().Equal("not_shipped");
        unused.Should().Equal("nobody_asks");
    }

    [Fact]
    public void Named_ReadsOnlyTheConstantsTheSourceMentions()
    {
        Named(["_audio.Play(AudioCueIds.UiClick);"]).Should().Equal(AudioCueIds.UiClick);
        Named(["_audio.Play(AudioCueIds.UiClicked);"]).Should().BeEmpty("a longer name is another name");
    }

    [Fact]
    public void Tables_ForEveryInput_NameShippedCues()
    {
        HashSet<string> shipped = Shipped().Select(cue => cue.Id).ToHashSet(StringComparer.Ordinal);

        Tables().Where(id => !shipped.Contains(id)).Should().BeEmpty();
    }

    [Fact]
    public void OtherPlayersSwings_AreTheirOwnCues_PlacedInTheWorld()
    {
        Dictionary<string, AudioCue> shipped = Shipped().ToDictionary(cue => cue.Id, StringComparer.Ordinal);
        foreach (ActionAnimationKind kind in (ActionAnimationKind[])[ActionAnimationKind.SwordSlash, ActionAnimationKind.AxeChop, ActionAnimationKind.PickaxeMine, ActionAnimationKind.Punch, ActionAnimationKind.BowShot, ActionAnimationKind.StaffCast])
        {
            string other = WorldSoundCues.OtherHandCue(kind)!;
            other.Should().NotBe(WorldSoundCues.ActionCue(kind, ConsumedSound.Silent, onTile: false), "others must not use up the hero's cue");
            shipped[other].Spatial.Should().BeTrue($"'{other}' pans and fades for others");
        }
    }

    private static List<AudioCue> Shipped()
    {
        AudioCatalog catalog = AudioCatalog.Parse(File.ReadAllText(Path.Combine(RepositoryPaths.Root, "resources", "audio", "audio.json")));
        return [.. catalog.Cues];
    }

    private static (IReadOnlyList<string> Missing, IReadOnlyList<string> Unused) Compare(IReadOnlyCollection<string> shipped, IReadOnlyCollection<string> asked) =>
        ([.. asked.Except(shipped).Order(StringComparer.Ordinal)], [.. shipped.Except(asked).Order(StringComparer.Ordinal)]);

    // The constants the client's source mentions, and the voices of the creature families, which are built.
    private static HashSet<string> Asked()
    {
        IEnumerable<string> sources = RepositoryPaths.ClientFiles()
            .Where(path => Path.GetFileName(path) != "AudioCueIds.cs")
            .Select(File.ReadAllText);
        HashSet<string> asked = new(Named(sources), StringComparer.Ordinal);
        foreach (CreatureFamily family in Enum.GetValues<CreatureFamily>())
        {
            foreach (CreatureSound sound in Enum.GetValues<CreatureSound>())
            {
                _ = asked.Add(CreatureFamilies.Cue(family, sound, boss: false));
                _ = asked.Add(CreatureFamilies.Cue(family, sound, boss: true));
            }
        }

        return asked;
    }

    [GeneratedRegex(@"AudioCueIds\.(\w+)")]
    private static partial Regex CueName();

    private static List<string> Named(IEnumerable<string> sources)
    {
        Dictionary<string, string> ids = typeof(AudioCueIds).GetFields(BindingFlags.Public | BindingFlags.Static)
            .ToDictionary(field => field.Name, field => (string)field.GetValue(null)!, StringComparer.Ordinal);
        HashSet<string> named = new(StringComparer.Ordinal);
        foreach (string source in sources)
        {
            foreach (Match match in CueName().Matches(source))
            {
                if (ids.TryGetValue(match.Groups[1].Value, out string? id))
                {
                    _ = named.Add(id);
                }
            }
        }

        return [.. named];
    }

    private static IEnumerable<string> Tables()
    {
        foreach (BiomeKind biome in Enum.GetValues<BiomeKind>())
        {
            yield return WorldSoundCues.AmbienceCue(biome, night: false);
            yield return WorldSoundCues.AmbienceCue(biome, night: true);
            foreach (WorldKind kind in Enum.GetValues<WorldKind>())
            {
                yield return WorldSoundCues.ExplorationMusic(kind, arena: false, biome, night: false);
                yield return WorldSoundCues.ExplorationMusic(kind, arena: false, biome, night: true);
            }

            foreach (SwimState swim in Enum.GetValues<SwimState>())
            {
                yield return WorldSoundCues.StepCue(biome, StructureKind.None, swim);
                yield return WorldSoundCues.LandingCue(swim);
            }
        }

        foreach (StructureKind floor in Enum.GetValues<StructureKind>())
        {
            yield return WorldSoundCues.StepCue(BiomeKind.LushPlains, floor, SwimState.Walking);
        }

        foreach (ActionAnimationKind kind in Enum.GetValues<ActionAnimationKind>())
        {
            foreach (ConsumedSound consumed in Enum.GetValues<ConsumedSound>())
            {
                if (WorldSoundCues.ActionCue(kind, consumed, onTile: true) is { } own)
                {
                    yield return own;
                }
            }

            if (WorldSoundCues.OtherHandCue(kind) is { } other)
            {
                yield return other;
            }
        }

        foreach (VfxClipId clip in Enum.GetValues<VfxClipId>())
        {
            if (WorldSoundCues.VfxCue(clip) is { } sheet)
            {
                yield return sheet;
            }
        }

        foreach (PropCategory category in Enum.GetValues<PropCategory>())
        {
            foreach (MapPropKind prop in Enum.GetValues<MapPropKind>())
            {
                yield return WorldSoundCues.HarvestCue(category, prop);
            }
        }

        foreach (ForgeSfxCue cue in Enum.GetValues<ForgeSfxCue>())
        {
            yield return WorldSoundCues.ForgeCue(cue);
        }

        foreach (PlayerTradeSfxCue cue in Enum.GetValues<PlayerTradeSfxCue>())
        {
            yield return WorldSoundCues.PlayerTradeCue(cue);
        }

        foreach (bool yes in (bool[])[false, true])
        {
            yield return WorldSoundCues.DoorCue(yes);
            yield return WorldSoundCues.TravelCue(yes);
            yield return WorldSoundCues.TradeCue(yes);
            yield return WorldSoundCues.EnchantCue(yes);
            yield return WorldSoundCues.RepairCue(yes);
            yield return WorldSoundCues.WheelCue(yes);
            yield return WorldSoundCues.ThunderCue(yes);
            yield return WorldSoundCues.BossCue(yes);
            yield return WorldSoundCues.WindowCue(yes);
        }
    }
}
