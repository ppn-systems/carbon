// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Reflection;
using System.Threading.Tasks;
using Carbon.App.Abstractions.Events;
using Carbon.App.Abstractions.World.Ports;
using Carbon.App.Rendering.Effects.Sheets;
using Carbon.Contracts.Entities.Attacks;
using Carbon.Contracts.Entities.Presence;
using Carbon.Creatures.Definitions;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.Assets.Decoders;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.OpenGL.Device;
using Carbon.Progression.Skills;
using Carbon.Testing;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Sheets are read away from the frame, uploaded a few at a time, and asked for before they are needed.</summary>
public sealed class SheetLoadingTests : IDisposable
{
    private static readonly VfxClipId[] s_large =
    [
        VfxClipId.ImpactBlueLarge, VfxClipId.ImpactGoldLarge, VfxClipId.ImpactHeavyLarge, VfxClipId.ExplosionEpicLarge,
        VfxClipId.BubbleBurstLarge,
    ];

    private readonly GraphicsDevice _device = new(HeadlessGl.Create());
    private readonly SpriteVfxLibrary _library;
    private readonly string _mod = Directory.CreateTempSubdirectory("carbon-vfx-").FullName;

    public SheetLoadingTests() => _library = SpriteVfxLibrary.Load(_device, TestMachine.Resources);

    public void Dispose()
    {
        _library.Dispose();
        _device.Dispose();
        Directory.Delete(_mod, recursive: true);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TryLoad_SheetThatIsGoneOrBroken_FailsOnceWithoutThrowing(bool gone)
    {
        const byte Id = 200;
        string sheet = Path.Combine(_mod, "bad.png");
        File.WriteAllText(sheet, "not a picture");
        File.WriteAllText(
            Path.Combine(_mod, "vfx.json"),
            $$"""{"schemaVersion":1,"clips":[{"id":{{Id}},"sheet":"bad.png","frameWidth":8,"frameHeight":8,"frameCount":1,"columns":1}]}""");
        using SpriteVfxLibrary library = SpriteVfxLibrary.Load(_device, TestMachine.Resources, [_mod]);
        if (gone)
        {
            File.Delete(sheet);
        }

        library.Request((VfxClipId)Id, pixelArt: false, out _).Should().BeTrue("nobody has read it yet");
        library.TryLoad((VfxClipId)Id, pixelArt: false, out _).Should().BeFalse();
        library.Upload();

        library.Request((VfxClipId)Id, pixelArt: false, out _).Should().BeFalse("it is not tried again");
        library.LoadingCount.Should().Be(0);
    }

    [Fact]
    public async Task Upload_TakesAFewSheetsAtATime()
    {
        foreach (VfxClipId id in s_large)
        {
            _library.Request(id, pixelArt: true, out _).Should().BeTrue();
        }

        await Eventually.CompletesAsync(Task.Run(this.ReadEverySheet), "every sheet is read");
        _library.LoadingCount.Should().Be(s_large.Length, "nothing is uploaded before the loop asks");

        List<int> taken = [];
        for (int call = 0; call < 3; call++)
        {
            int before = _library.LoadingCount;
            _library.Upload();
            taken.Add(before - _library.LoadingCount);
        }

        taken.Should().Equal(2, 2, 1);
        s_large.Count(id => _library.TryGet(id, true, out SpriteVfxLibrary.LoadedClip? _)).Should().Be(s_large.Length);
    }

    // Waits for the reads without uploading, which only the loader can do.
    private void ReadEverySheet()
    {
        VfxSheetLoader loader = (VfxSheetLoader)typeof(SpriteVfxLibrary).GetFields(BindingFlags.Instance | BindingFlags.NonPublic)
            .Single(static f => f.FieldType == typeof(VfxSheetLoader)).GetValue(_library)!;
        for (int slot = 0; slot < 512; slot++)
        {
            loader.Wait(slot);
        }
    }

    [Fact]
    public void Dispose_WithSheetsLoading_LeavesNoJobAndNoTexture()
    {
        _library.TryLoad(VfxClipId.ImpactBlueSmall, pixelArt: false, out SpriteVfxLibrary.LoadedClip? ready).Should().BeTrue();
        foreach (VfxClipId id in s_large)
        {
            _ = _library.Request(id, pixelArt: true, out _);
        }

        _library.Dispose();
        _library.Upload();

        _library.LoadingCount.Should().Be(0);
        _library.TryGet(s_large[0], pixelArt: true, out _).Should().BeFalse();
        Action bind = () => ready!.Texture.Bind();
        bind.Should().Throw<ObjectDisposedException>();
    }

    [Fact]
    public void TryLoad_PixelArt_UploadsEveryFrameHalved()
    {
        ResolvedVfxClip spec = VfxManifestMerger.Merge(VfxManifest.LoadOrNull(TestMachine.Resources, out string? directory), directory, null)
            .Single(static c => c.Id == (byte)VfxClipId.ImpactBlueLarge);
        DecodedImage file;
        using (FileStream stream = File.OpenRead(spec.SheetPath))
        {
            file = ImageDecoder.Decode(stream);
        }

        SpriteVfxLibrary.LoadedClip? clip = null;
        byte[] uploaded = HeadlessGl.CapturePixels(() => _library.TryLoad(VfxClipId.ImpactBlueLarge, pixelArt: true, out clip));

        clip!.Frames.Should().HaveSameCount(spec.Frames);
        for (int i = 0; i < spec.Frames.Length; i++)
        {
            RectangleF from = spec.Frames[i];
            RectangleF to = clip.Frames[i];
            byte[] expected = new byte[(int)to.Width * (int)to.Height * 4];
            VfxPixelSnap.Halve(
                file.Pixels, file.Width, (int)from.X, (int)from.Y, (int)from.Width, (int)from.Height, expected, (int)to.Width, 0, 0);
            for (int row = 0; row < (int)to.Height; row++)
            {
                uploaded.AsSpan(((((int)to.Y + row) * (int)clip.Texture.Width) + (int)to.X) * 4, (int)to.Width * 4).ToArray()
                    .Should().Equal(expected.AsSpan(row * (int)to.Width * 4, (int)to.Width * 4).ToArray(), "frame {0}, row {1}", i, row);
            }
        }
    }

    [Fact]
    public void Layer_SheetNotReady_PlaysOnAndIsDrawnFromWhenItIsThere()
    {
        SpriteVfxLayer layer = new();
        IWorldReadModel world = QuietWorld.For<IWorldReadModel>();
        world.RemoteEntities.Returns([]);
        world.Events.When(w => w.DrainVfxEvents(Arg.Any<List<WorldVfxEvent>>()))
            .Do(call => call.Arg<List<WorldVfxEvent>>().Add(new WorldVfxEvent(VfxClipId.BubbleBurstLarge, Vector2.Zero)));

        layer.Update(world, world.Events, _library, 0.01f);
        int active = layer.ActiveCount;
        bool drawnAtOnce = layer.TryDescribe(0, _library, out _);
        world.Events.ClearReceivedCalls();
        world.Events.When(w => w.DrainVfxEvents(Arg.Any<List<WorldVfxEvent>>())).Do(call => call.Arg<List<WorldVfxEvent>>().Clear());
        layer.Update(world, world.Events, _library, 0.5f);
        _ = _library.TryLoad(VfxClipId.BubbleBurstLarge, pixelArt: false, out _);

        active.Should().Be(1);
        drawnAtOnce.Should().BeFalse("no upload has run");
        layer.TryDescribe(0, _library, out SpriteVfxLayer.SheetDraw draw).Should().BeTrue();
        draw.Frame.Should().BeGreaterThan(0, "the time it waited has passed");
    }

    [Fact]
    public void Forecast_AsksForTheAttacksTheMonstersInViewCanUse()
    {
        StillWorld world = new();
        MonsterDefinition monster = MonsterWithAnEliteSheet(world);
        world.Entities.Clear();
        world.Add(9UL, EntityKind.Monster, "Foe", Vector2.Zero, monster.ArchetypeId);
        SheetForecast forecast = new();

        forecast.Ask(world, world, _library, pixelArt: false);
        int ordinary = _library.LoadingCount;
        world.Entities[0] = world.Entities[0] with { Rank = MonsterRank.Elite };
        forecast.Ask(world, world, _library, pixelArt: false);

        ordinary.Should().Be(Sheets(world, monster.ArchetypeId, MonsterRank.Normal), "an elite's attacks are not asked for yet");
        _library.LoadingCount.Should().Be(Sheets(world, monster.ArchetypeId, MonsterRank.Elite));
    }

    [Fact]
    public void Forecast_AsksForTheSheetsOfAnEquippedGroundSkill()
    {
        StillWorld world = new();
        world.Entities.Clear();
        ushort id = 0;
        for (ushort candidate = 1; candidate < 100 && id == 0; candidate++)
        {
            id = world.Skills.Current.TryGet(candidate, out SkillDefinition? skill) && skill.EffectKind == SkillEffectKind.GroundNova
                ? candidate
                : (ushort)0;
        }

        world.EquippedSkill = id;

        new SheetForecast().Ask(world, world, _library, pixelArt: false);

        id.Should().NotBe(0);
        _library.LoadingCount.Should().BePositive();
    }

    [Fact]
    public async Task LookupsAndForecast_InSteadyState_AllocateNothing()
    {
        StillWorld world = new();
        world.Add(9UL, EntityKind.Monster, "Foe", Vector2.Zero, MonsterWithAnEliteSheet(world).ArchetypeId);
        SheetForecast forecast = new();
        _ = _library.TryLoad(VfxClipId.BubbleBurstLarge, pixelArt: true, out _);
        forecast.Ask(world, world, _library, pixelArt: true);
        await Eventually.UntilAsync(() => _library.LoadingCount == 0, "every sheet asked for is read", _library.Upload);

        AllocationResult result = AllocationProbe.Measure(200, 50, round =>
        {
            _library.Upload();
            forecast.Ask(world, world, _library, pixelArt: true);
            _ = _library.TryGet(VfxClipId.BubbleBurstLarge, pixelArt: true, out SpriteVfxLibrary.LoadedClip? _);
        });

        result.Bytes.Should().Be(0, result.ToString());
    }

    private static MonsterDefinition MonsterWithAnEliteSheet(StillWorld world)
    {
        foreach (MonsterDefinition definition in world.Monsters.Current.Definitions)
        {
            if (Sheets(world, definition.ArchetypeId, MonsterRank.Elite) > Sheets(world, definition.ArchetypeId, MonsterRank.Normal))
            {
                return definition;
            }
        }

        throw new InvalidOperationException("No monster has an attack sheet of its own for elites.");
    }

    // How many sheets the attacks of this look show at this rank.
    private static int Sheets(StillWorld world, ushort archetype, MonsterRank rank) => world.Monsters.Current.Definitions.ToArray()
        .Where(d => d.ArchetypeId == archetype)
        .SelectMany(static d => d.Attacks)
        .Where(a => a.RequiredRank <= (byte)rank && a.VisualVfxId != 0)
        .Select(static a => a.VisualVfxId)
        .Distinct()
        .Count();
}
