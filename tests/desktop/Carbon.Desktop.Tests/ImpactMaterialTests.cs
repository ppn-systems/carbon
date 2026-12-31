// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Text.Json;
using Carbon.Contracts.Entities.Presence;
using Carbon.Desktop.Abstractions.Events;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.Rendering.Feedback;
using Carbon.Desktop.Rendering.Feedback.NumbersAndImpacts;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Animation.Compiled;
using Carbon.Desktop.VectorArt.Animation.Poses;
using Carbon.Graphics.Batching.Common;
using Carbon.Testing;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Hits look like what they strike, others' hits show too, and kills leave a stain (docs/art/combat-animation.md §3.4).</summary>
public sealed class ImpactMaterialTests
{
    private const float Dt = 1f / 60f;

    private static StrikeImpactEvent Hit(bool local = false, bool killed = false, float x = 10f, ulong defender = 42UL) =>
        new(local ? 1UL : 2UL, defender, new Vector2(x, 0f), 5f, 50f, false, killed, local, false);

    [Fact]
    public void MonsterArt_EveryMonster_NamesItsMaterial()
    {
        string[] files = Directory.GetFiles(Path.Combine(RepositoryPaths.Root, "resources", "art", "monsters"), "*.cvg.json");
        files.Should().NotBeEmpty();
        Dictionary<string, ImpactMaterial> materials = [];
        foreach (string file in files)
        {
            using JsonDocument document = JsonDocument.Parse(File.ReadAllText(file));
            document.RootElement.TryGetProperty("impactMaterial", out JsonElement value).Should().BeTrue($"{Path.GetFileName(file)} needs impactMaterial");
            Enum.TryParse(value.GetString(), ignoreCase: true, out ImpactMaterial material).Should().BeTrue($"{Path.GetFileName(file)} names a material");
            materials[document.RootElement.GetProperty("id").GetString()!] = material;
        }

        materials["rock_golem"].Should().Be(ImpactMaterial.Stone);
        materials["elder_rootwarden"].Should().Be(ImpactMaterial.Wood);
        materials["skeleton_archer"].Should().Be(ImpactMaterial.Bone);
        materials["wild_slime"].Should().Be(ImpactMaterial.Slime);
    }

    [Fact]
    public void TryResolve_AMonsterInView_GivesItsArtsMaterialAndTheWayFromTheAttacker()
    {
        VectorArtLibrary art = VectorArtLibrary.LoadOrDefault()!;
        ImpactTargetResolver resolver = new();
        resolver.Bind(Living(Ally(), Golem(art)), new Dying(), art);
        StrikeImpactEvent hit = Hit(x: 30f);

        resolver.TryResolve(in hit, out ImpactTarget target).Should().BeTrue();
        target.Material.Should().Be(ImpactMaterial.Stone);
        target.Away.Should().Be(new Vector2(30f, 0f));

        StrikeImpactEvent onPlayer = Hit(defender: 2UL);
        resolver.TryResolve(in onPlayer, out _).Should().BeFalse("players are not monsters");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TryResolve_AMonsterAlreadyDying_IsStillFoundForEveryHitOfThatFrame(bool killed)
    {
        VectorArtLibrary art = VectorArtLibrary.LoadOrDefault()!;
        ImpactTargetResolver resolver = new();
        resolver.Bind(Living(Ally()), new Dying(Golem(art)), art);
        StrikeImpactEvent hit = Hit(x: 30f, killed: killed);

        resolver.TryResolve(in hit, out ImpactTarget target).Should().BeTrue();
        target.Material.Should().Be(ImpactMaterial.Stone);
    }

    private static RemoteEntityView Ally() => new(2UL, EntityKind.Player, "ally", Vector2.Zero, Vector2.Zero, 8f, 10f, 10f);

    private static RemoteEntityView Golem(VectorArtLibrary art)
    {
        ushort golem = 0;
        for (ushort id = 1; id < 200 && golem == 0; id++)
        {
            golem = art.TryGetMonster(id, out CompiledVectorRig? rig) && rig.Id == "rock_golem" ? id : golem;
        }

        golem.Should().BeGreaterThan(0);
        return new RemoteEntityView(42UL, EntityKind.Monster, "golem", new Vector2(30f, 0f), Vector2.Zero, 8f, 10f, 10f, ArchetypeId: golem);
    }

    private static IWorldTerrainView Living(params RemoteEntityView[] entities)
    {
        IWorldTerrainView living = Substitute.For<IWorldTerrainView>();
        living.RemoteEntities.Returns(entities);
        return living;
    }

    private sealed class Dying(params RemoteEntityView[] monsters) : IWorldDyingMonsterView
    {
        public int CopyDyingMonstersTo(Span<DyingMonsterView> destination)
        {
            for (int i = 0; i < monsters.Length; i++)
            {
                destination[i] = new DyingMonsterView(monsters[i], 0f);
            }

            return monsters.Length;
        }
    }

    [Fact]
    public void Step_AnothersHitOnAMonster_ThrowsAHalfBurstAndNothingElse()
    {
        ImpactPresenter presenter = Presenter(ImpactMaterial.Bone);
        Sink sink = new();

        presenter.Step(default, Vector2.UnitX, [Hit()], Dt, ImpactFeelOptions.Default, sink);

        sink.Bursts.Should().Equal((ImpactMaterial.Bone, 0.5f, false));
        presenter.Trauma.Should().Be(0f);
        presenter.IsFrozen.Should().BeFalse();
        presenter.FlashFor(42UL).Should().Be(0f);
        presenter.Stains.Count.Should().Be(0);
    }

    [Fact]
    public void Step_AnothersHitOnAPlayer_ThrowsNothing()
    {
        ImpactPresenter presenter = new() { Targets = new Monsters(ImpactMaterial.Bone, false) };
        Sink sink = new();

        presenter.Step(default, Vector2.UnitX, [Hit()], Dt, ImpactFeelOptions.Default, sink);

        sink.Bursts.Should().BeEmpty();
    }

    [Fact]
    public void Step_ManyOthersHits_AtMostEightBurstsAFrame()
    {
        ImpactPresenter presenter = Presenter(ImpactMaterial.Slime);
        Sink sink = new();
        StrikeImpactEvent[] hits = new StrikeImpactEvent[20];
        Array.Fill(hits, Hit());

        presenter.Step(default, Vector2.UnitX, hits, Dt, ImpactFeelOptions.Default, sink);
        sink.Bursts.Should().HaveCount(ImpactPresenter.MaxOtherBursts).And.HaveCount(8);

        presenter.Step(default, Vector2.UnitX, hits, Dt, ImpactFeelOptions.Default, sink);
        sink.Bursts.Should().HaveCount(16, "the limit is per frame");
    }

    [Fact]
    public void Step_AnothersHitOffScreen_ThrowsNothing()
    {
        ImpactPresenter presenter = Presenter(ImpactMaterial.Stone);
        presenter.ViewBounds = new RectangleF(-100f, -100f, 200f, 200f);
        Sink sink = new();

        presenter.Step(default, Vector2.UnitX, [Hit(x: 500f), Hit(x: 50f)], Dt, ImpactFeelOptions.Default, sink);

        sink.Bursts.Should().ContainSingle();
    }

    [Fact]
    public void Step_LowPreset_NoAlliesBurstsAndNoStains()
    {
        ImpactPresenter presenter = Presenter(ImpactMaterial.Stone);
        presenter.AlliesAndStains = false;
        Sink sink = new();

        presenter.Step(default, Vector2.UnitX, [Hit(killed: true), Hit(local: true, killed: true)], Dt, ImpactFeelOptions.Default, sink);

        sink.Bursts.Should().ContainSingle("the own hit still shows").Which.Intensity.Should().Be(1.6f);
        presenter.Stains.Count.Should().Be(0);
    }

    [Fact]
    public void Step_Kill_ThrowsMoreOfTheSameAndLeavesAStain()
    {
        ImpactPresenter presenter = Presenter(ImpactMaterial.Chitin);
        Sink sink = new();

        presenter.Step(default, Vector2.UnitX, [Hit(local: true, killed: true, x: 1f), Hit(killed: true, x: 2f)], Dt, ImpactFeelOptions.Default, sink);

        sink.Bursts.Should().BeEquivalentTo([(ImpactMaterial.Chitin, 1.6f, false), (ImpactMaterial.Chitin, 0.8f, false)]);
        presenter.Stains.HasStainAt(new Vector2(1f, 0f)).Should().BeTrue();
        presenter.Stains.HasStainAt(new Vector2(2f, 0f)).Should().BeTrue();
    }

    [Fact]
    public void Stains_LastSixSeconds_AtMostTwentyFourOldestReplaced()
    {
        ImpactStains stains = new();
        for (int i = 0; i < 25; i++)
        {
            stains.Add(new Vector2(i, 0f), ImpactMaterial.Flesh, 8f);
        }

        stains.Count.Should().Be(24);
        stains.HasStainAt(Vector2.Zero).Should().BeFalse("the oldest made room");
        stains.HasStainAt(new Vector2(24f, 0f)).Should().BeTrue();

        stains.Update(5.9f);
        stains.Count.Should().Be(24);
        stains.Update(0.2f);
        stains.Count.Should().Be(0);
    }

    [Fact]
    public void Step_ReducedFlashes_IsHandedToTheBurst()
    {
        ImpactPresenter presenter = Presenter(ImpactMaterial.Ember);
        Sink sink = new();

        presenter.Step(default, Vector2.UnitX, [Hit()], Dt, new ImpactFeelOptions(ReduceFlashes: true), sink);

        sink.Bursts.Should().ContainSingle().Which.Calm.Should().BeTrue();
    }

    [Theory]
    [InlineData(ImpactMaterial.Wood)]
    [InlineData(ImpactMaterial.Stone)]
    [InlineData(ImpactMaterial.Bone)]
    [InlineData(ImpactMaterial.Slime)]
    [InlineData(ImpactMaterial.Spectral)]
    [InlineData(ImpactMaterial.Ember)]
    [InlineData(ImpactMaterial.Chitin)]
    public void Burst_ReducedFlashes_HasNoBrightGlints(ImpactMaterial material)
    {
        DebrisParticleEmitter full = new();
        DebrisParticleEmitter calm = new();

        full.SpawnStrikeBurst(Vector2.Zero, Vector2.UnitX, material, 1f);
        calm.SpawnStrikeBurst(Vector2.Zero, Vector2.UnitX, material, 1f, reducedFlashes: true);

        full.CountLive(ImpactMaterialColors.Glint(material)).Should().BePositive();
        calm.CountLive(ImpactMaterialColors.Glint(material)).Should().Be(0);
        calm.CountLive(ImpactMaterialColors.Body(material)).Should().Be(calm.LiveParticleCount);
    }

    [Fact]
    public void Burst_Flesh_KeepsItsPalette()
    {
        DebrisParticleEmitter emitter = new();

        emitter.SpawnStrikeBurst(Vector2.Zero, Vector2.UnitX, ImpactMaterial.Flesh, 1f, reducedFlashes: true);

        emitter.CountLive(new ColorRgba(225, 29, 72, 255)).Should().Be(6);
        emitter.CountLive(new ColorRgba(255, 241, 242, 255)).Should().Be(3);
    }

    private static ImpactPresenter Presenter(ImpactMaterial material) => new() { Targets = new Monsters(material, true) };

    private sealed class Monsters(ImpactMaterial material, bool isMonster) : IImpactTargets
    {
        public bool TryResolve(in StrikeImpactEvent hit, out ImpactTarget target)
        {
            target = new ImpactTarget(material, Vector2.UnitX, 8f);
            return isMonster;
        }
    }

    private sealed class Sink : IImpactParticleSink
    {
        public List<(ImpactMaterial Material, float Intensity, bool Calm)> Bursts { get; } = [];

        public void SpawnStrikeBurst(Vector2 position, Vector2 direction, ImpactMaterial material, float intensity, bool reducedFlashes = false) =>
            this.Bursts.Add((material, intensity, reducedFlashes));
    }
}
