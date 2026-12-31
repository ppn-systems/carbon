// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using System.Threading;
using Carbon.Contracts.Entities.Pets;
using Carbon.Contracts.Entities.Presence;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Activities;
using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Desktop.Networking.Core.Companions;
using Carbon.Desktop.Networking.Core.Entities;
using Carbon.Desktop.Rendering.World.Actors.Badges;
using Carbon.Desktop.Rendering.World.Actors.Mounts;
using Carbon.Desktop.VectorArt.Animation.Compiled;
using Carbon.Graphics.Animation.Directions;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

public sealed class PetSettlingTests
{
    private const float Frame = 1f / 60f;
    private const float ArtPixel = 1.5f;

    private static readonly Vector2 s_home = new(100f, 100f);
    private static readonly Vector2 s_east = new(1f, 0f);

    [Fact]
    public void A_pet_sits_after_four_seconds_and_rises_when_it_moves()
    {
        Stage stage = new();

        stage.Run(3.9f);
        stage.Pet.Repose!.Posture.Act.Should().Be(PetAct.None);

        stage.Run(0.2f);
        stage.Pet.Repose.Posture.Act.Should().Be(PetAct.Sits);

        stage.Pet.Walks(new Vector2(40f, 0f));
        stage.Run(Frame);
        stage.Pet.Repose.Posture.Act.Should().Be(PetAct.None, "it rises in the frame it moves");
    }

    [Fact]
    public void Advance_APetThatFights_DoesNotSit()
    {
        Stage stage = new();
        stage.Run(5f);

        stage.Pet.Swing(ActionAnimationKind.MonsterStrike);
        stage.Run(Frame);

        stage.Pet.Repose!.Posture.Act.Should().Be(PetAct.None);
    }

    [Fact]
    public void Advance_APlayerBesideASittingPet_TurnsItTheWayTheyFace()
    {
        Stage stage = new();

        stage.Run(5f, (s_home + new Vector2(40f, 0f), s_east));

        stage.Pet.Repose!.Facing(stage.Pet.Motion.FacingDir).Should().Be(s_east);

        stage.Run(Frame, (s_home + new Vector2(70f, 0f), s_east));
        stage.Pet.Repose.Facing(stage.Pet.Motion.FacingDir).Should().Be(stage.Pet.Motion.FacingDir, "beyond 64 px it keeps its own way");
    }

    [Fact]
    public void Advance_APetOutOfTheWater_ShakesForAMomentThenSits()
    {
        Stage stage = new();
        stage.Pet.Repose!.IsWet = true;

        stage.Run(PetSettling.ShakeAfterStillSeconds + Frame);
        stage.Pet.Repose.Posture.Act.Should().Be(PetAct.Shakes);

        stage.Run(PetPosture.ShakeSeconds + Frame);
        stage.Pet.Repose.Posture.Act.Should().Be(PetAct.None);

        stage.Run(4.1f);
        stage.Pet.Repose.Posture.Act.Should().Be(PetAct.Sits);
    }

    [Fact]
    public void Advance_AShakeCutShortByAStep_ShakesAgainOnceItStands()
    {
        Stage stage = new();
        stage.Pet.Repose!.IsWet = true;
        stage.Run(PetSettling.ShakeAfterStillSeconds + Frame);
        stage.Pet.Repose.Posture.Act.Should().Be(PetAct.Shakes);

        stage.Pet.Walks(new Vector2(40f, 0f));
        stage.Run(Frame);
        stage.Pet.Walks(Vector2.Zero);
        stage.Run(PetSettling.ShakeAfterStillSeconds + Frame);

        stage.Pet.Repose.Posture.Act.Should().Be(PetAct.Shakes);
    }

    [Fact]
    public void Advance_AWetPetThatJustSwung_DoesNotShakeBetweenBites()
    {
        Stage stage = new();
        stage.Pet.Repose!.IsWet = true;
        stage.Pet.Swing(ActionAnimationKind.MonsterStrike);
        stage.Run(Frame);
        stage.Pet.Action.Stop();

        stage.Run(PetSettling.ShakeAfterSwingSeconds - 0.2f);
        stage.Pet.Repose.Posture.Act.Should().Be(PetAct.None);

        stage.Run(0.3f);
        stage.Pet.Repose.Posture.Act.Should().Be(PetAct.Shakes);
    }

    [Fact]
    public void Every_tameable_species_has_a_rest_and_a_shake_clip()
    {
        using JsonDocument pets = JsonDocument.Parse(File.ReadAllText(Path.Combine(ConfigDirectory(), "pets.json")));
        using JsonDocument monsters = JsonDocument.Parse(File.ReadAllText(Path.Combine(ConfigDirectory(), "monsters.json")));
        string[] species = [.. pets.RootElement.GetProperty("species").EnumerateArray().Select(s => s.GetProperty("monster").GetString()!)];
        species.Should().NotBeEmpty();

        foreach (string id in species)
        {
            CompiledVectorRig rig = Rig(monsters, id);
            rig.TryGetAnimation(PetPose.Rest, out _).Should().BeTrue($"{id} sits");
            rig.TryGetAnimation(PetPose.Shake, out _).Should().BeTrue($"{id} shakes");
        }
    }

    [Fact]
    public void Over_ReduceMotion_HoldsTheSittingPoseAndLeavesTheShakeOut()
    {
        using JsonDocument monsters = JsonDocument.Parse(File.ReadAllText(Path.Combine(ConfigDirectory(), "monsters.json")));
        CompiledVectorRig wolf = Rig(monsters, "frost_wolf");
        MonsterClip standing = new("idle", 1f, false);

        PetPose.Over(standing, new PetPosture(PetAct.Sits, 7f), wolf, Direction8.South, reduceMotion: true).Should().Be(new MonsterClip(PetPose.Rest, 0f, false));
        PetPose.Over(standing, new PetPosture(PetAct.Shakes, 0.4f), wolf, Direction8.South, reduceMotion: true).Should().Be(standing);
        PetPose.Over(standing, new PetPosture(PetAct.Sits, 7f), wolf, Direction8.West, reduceMotion: false).Clip.Should().Be(PetPose.RestSide);
    }

    [Theory]
    [InlineData(ArtPixel, false, true)]
    [InlineData(ArtPixel, true, false)]
    [InlineData(0f, false, false)]
    public void Draw_Drops_AreLeftOutOnLowAndWithReduceMotion(float lineThickness, bool reduceMotion, bool drawn)
    {
        using HeadlessGeometry geometry = new(lineThickness);

        PetDrops.Draw(geometry.Batch, s_home, 28f, 0.2f, 7UL, reduceMotion);

        (geometry.VertexCount > 0).Should().Be(drawn);
    }

    [Fact]
    public void Villagers_and_pets_at_rest_allocate_nothing()
    {
        Stage stage = new();
        for (ulong id = 2; id <= 60; id++)
        {
            stage.Add(id, s_home + new Vector2(id * 8f, 0f));
        }

        stage.Run(6f);
        using HeadlessGeometry geometry = new(ArtPixel);

        AllocationResult window = AllocationProbe.Measure(600, warmupIterations: 600, _ =>
        {
            geometry.Clear();
            stage.Settling.Advance(Frame, stage.World, (s_home, s_east), chunks: null, PetView.Empty);
            PetDrops.Draw(geometry.Batch, s_home, 28f, 0.3f, 7UL, reduceMotion: false);
        });

        window.Bytes.Should().Be(0);
    }

    [Fact]
    public void A_fed_pet_is_glad_once()
    {
        Stage stage = new();
        stage.Run(1f);
        stage.Told = Told(1U, PetResult.Fed, 1UL);

        stage.Run(0.1f);
        stage.Pet.Repose!.Posture.Act.Should().Be(PetAct.Glad);
        stage.Run(PetPosture.GladSeconds);
        stage.Pet.Repose!.Posture.Act.Should().NotBe(PetAct.Glad);

        stage.Told = Told(2U, PetResult.Fed, 1UL);
        stage.Run(1f);
        stage.Pet.Repose!.Posture.Act.Should().NotBe(PetAct.Glad, "once in twenty seconds at most");
    }

    [Fact]
    public void A_pet_with_a_new_level_is_glad_in_its_new_body()
    {
        Stage stage = new() { Told = Told(1U, PetResult.LevelUp, 2UL) };
        stage.Run(1f);
        stage.Pet.Repose!.Posture.Act.Should().NotBe(PetAct.Glad, "the view names another body");

        RemoteEntityState body = stage.Add(2UL, s_home + new Vector2(20f, 0f));
        stage.Run(0.1f);

        body.Repose!.Posture.Act.Should().Be(PetAct.Glad);
    }

    [Fact]
    public void A_step_ends_the_gladness()
    {
        Stage stage = new() { Told = Told(1U, PetResult.Fed, 1UL) };
        stage.Run(0.1f);
        stage.Pet.Walks(new Vector2(40f, 0f));

        stage.Run(Frame);

        stage.Pet.Repose!.Posture.Act.Should().NotBe(PetAct.Glad);
    }

    private static PetView Told(uint serial, PetResult result, ulong body) =>
        PetView.Empty with { Serial = serial, Result = result, ActiveNetworkId = body };

    private static string ConfigDirectory()
    {
        DirectoryInfo? at = new(AppContext.BaseDirectory);
        while (at is not null && !File.Exists(Path.Combine(at.FullName, "resources", "config", "pets.json")))
        {
            at = at.Parent;
        }

        return Path.Combine(at!.FullName, "resources", "config");
    }

    private static CompiledVectorRig Rig(JsonDocument monsters, string id)
    {
        ushort archetype = monsters.RootElement.GetProperty("monsters").EnumerateArray()
            .Single(m => m.GetProperty("id").GetString() == id).GetProperty("archetypeId").GetUInt16();
        HeroArt.Library.TryGetMonster(archetype, out CompiledVectorRig? rig).Should().BeTrue();
        return rig!;
    }

    private sealed class Stage
    {
        public Stage() => this.Pet = this.Add(1, s_home);

        public EntityRoster World { get; } = new(new Lock());

        public PetSettling Settling { get; } = new();

        public PetView Told { get; set; } = PetView.Empty;

        public RemoteEntityState Pet { get; }

        public RemoteEntityState Add(ulong id, Vector2 at)
        {
            RemoteEntityState pet = FigureMoves.Figure(id, EntityKind.Pet, at);
            this.World.Came(pet, serverTime: 0.0, player: at);
            return pet;
        }

        public void Run(float seconds, (Vector2, Vector2)? player = null)
        {
            for (float elapsed = 0f; elapsed < seconds - 0.0001f; elapsed += Frame)
            {
                this.Settling.Advance(Frame, this.World, player, chunks: null, this.Told);
            }
        }
    }
}
