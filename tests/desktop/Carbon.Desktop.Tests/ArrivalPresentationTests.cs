// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using System.Threading.Tasks;
using Carbon.Contracts.Entities.Attacks;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Entities.Presence.S2C;
using Carbon.Creatures.Spawning;
using Carbon.Desktop.Abstractions.Configuration.Launch;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Activities;
using Carbon.Desktop.Abstractions.World.Activities.Runs;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Hud.Elements.Trackers;
using Carbon.Desktop.Networking.Replication;
using Carbon.Desktop.Networking.Session;
using Carbon.Desktop.Rendering.Camera;
using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.Rendering.Feedback.NumbersAndImpacts;
using Carbon.Desktop.Rendering.World.Actors;
using Carbon.Desktop.Rendering.World.Actors.Badges;
using Carbon.Desktop.Rendering.World.Bosses;
using Carbon.Desktop.Rendering.World.Loot;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Animation.Poses.Arrivals;
using Carbon.Desktop.VectorArt.Compilation.Rigs;
using Carbon.Desktop.VectorArt.Compiled.Rigs;
using Carbon.Graphics.Batching.Camera;
using Carbon.Graphics.Batching.Common;
using Carbon.Maps.Rift;
using Carbon.Maps.Tower;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>How the client plays an arrival, a phase and the omen of the world boss (ADR-134).</summary>
public sealed class ArrivalPresentationTests
{
    private const ulong Id = 700UL;

    private static readonly VectorArtLibrary s_art = VectorArtLibrary.LoadOrDefault()!;

    [Fact]
    public async Task FirstSpawn_WithTheBit_StartsAnArrival_AndWithoutItNone()
    {
        MultiplayerSession session = new(new ServerOptions(), new PathOptions());
        using EntityEnteredViewEvent newcomer = Spawn(Id, ActorVisualEffectMask.Arriving);
        using EntityEnteredViewEvent resident = Spawn(Id + 1, ActorVisualEffectMask.None);

        session.Feature<RemoteEntitySession>().OnEntityEnteredViewEvent(newcomer);
        session.Feature<RemoteEntitySession>().OnEntityEnteredViewEvent(resident);
        session.Feature<RemoteFrameSession>().Advance(0.1f, PetView.Empty);

        View(session, Id).ArrivalSeconds.Should().BeApproximately(0.1f, 1e-4f);
        View(session, Id + 1).ArrivalSeconds.Should().Be(float.PositiveInfinity);
        await session.DisposeAsync().ConfigureAwait(true);
    }

    [Fact]
    public async Task SpawnSentAgain_RestartsNothing()
    {
        MultiplayerSession session = new(new ServerOptions(), new PathOptions());
        using EntityEnteredViewEvent newcomer = Spawn(Id, ActorVisualEffectMask.Arriving);
        session.Feature<RemoteEntitySession>().OnEntityEnteredViewEvent(newcomer);
        session.Feature<RemoteFrameSession>().Advance(0.3f, PetView.Empty);

        session.Feature<RemoteEntitySession>().OnEntityEnteredViewEvent(newcomer);

        View(session, Id).ArrivalSeconds.Should().BeApproximately(0.3f, 1e-4f);
        await session.DisposeAsync().ConfigureAwait(true);
    }

    [Theory]
    [InlineData((byte)MonsterRank.Normal)]
    [InlineData((byte)MonsterRank.Boss)]
    public async Task BitGoneEarly_LeavesATenthOfASecond(byte rank)
    {
        MultiplayerSession session = new(new ServerOptions(), new PathOptions());
        using EntityEnteredViewEvent newcomer = Spawn(Id, ActorVisualEffectMask.Arriving, rank);
        using EntityEnteredViewEvent done = Spawn(Id, ActorVisualEffectMask.None, rank);
        session.Feature<RemoteEntitySession>().OnEntityEnteredViewEvent(newcomer);
        session.Feature<RemoteFrameSession>().Advance(0.2f, PetView.Empty);

        session.Feature<RemoteEntitySession>().OnEntityEnteredViewEvent(done);

        float duration = MonsterArrival.SecondsOf((MonsterRank)rank);
        View(session, Id).ArrivalSeconds.Should().BeApproximately(duration - ArrivalBeats.CatchUpSeconds, 1e-4f);
        await session.DisposeAsync().ConfigureAwait(true);
    }

    [Fact]
    public async Task Newcomer_FirstSeen_FacesThePlayer_AndASpawnSentAgainKeepsThat()
    {
        MultiplayerSession session = new(new ServerOptions(), new PathOptions());
        using EntityEnteredViewEvent newcomer = Spawn(Id, ActorVisualEffectMask.Arriving);
        newcomer.PositionX = 96f;
        newcomer.PositionY = 0f;
        using EntityEnteredViewEvent resident = Spawn(Id + 1, ActorVisualEffectMask.None);
        resident.PositionX = 96f;
        resident.PositionY = 0f;

        session.Feature<RemoteEntitySession>().OnEntityEnteredViewEvent(newcomer);
        session.Feature<RemoteEntitySession>().OnEntityEnteredViewEvent(resident);
        Vector2 toPlayer = Vector2.Normalize(session.LocalPlayerInterpolatedPosition - new Vector2(96f, 0f));
        View(session, Id).FacingDirection.Should().Be(toPlayer);
        View(session, Id + 1).FacingDirection.Should().Be(new Vector2(0f, 1f));
        session.Feature<RemoteEntitySession>().OnEntityEnteredViewEvent(newcomer);

        View(session, Id).FacingDirection.Should().Be(toPlayer);
        await session.DisposeAsync().ConfigureAwait(true);
    }

    [Fact]
    public void Gear_OfAFigureThatIsNotYetThere_IsNotDrawn()
    {
        const ushort sword = 3;

        VerticesOfABoss(float.PositiveInfinity, sword).Should().BeGreaterThan(VerticesOfABoss(float.PositiveInfinity, 0), "a sword is drawn");
        VerticesOfABoss(0.1f, sword).Should().Be(VerticesOfABoss(0.1f, 0));
    }

    [Fact]
    public async Task RunCard_FoldsWhileABossArrives()
    {
        MultiplayerSession session = new(new ServerOptions(), new PathOptions());
        using EntityEnteredViewEvent ordinary = Spawn(Id, ActorVisualEffectMask.Arriving);
        using EntityEnteredViewEvent boss = Spawn(Id + 1, ActorVisualEffectMask.Arriving, (byte)MonsterRank.Boss);
        session.Feature<RemoteEntitySession>().OnEntityEnteredViewEvent(ordinary);
        session.Feature<RemoteFrameSession>().Advance(0.1f, PetView.Empty);
        RunCardFold.IsFolded(session).Should().BeFalse("only a boss folds it");

        session.Feature<RemoteEntitySession>().OnEntityEnteredViewEvent(boss);
        session.Feature<RemoteFrameSession>().Advance(0.1f, PetView.Empty);
        RunCardFold.IsFolded(session).Should().BeTrue();
        session.Feature<RemoteFrameSession>().Advance(MonsterArrival.BossSeconds, PetView.Empty);
        RunCardFold.IsFolded(session).Should().BeTrue("the view still leans");
        session.Feature<RemoteFrameSession>().Advance(ArrivalBeats.LeanOutSeconds, PetView.Empty);

        RunCardFold.IsFolded(session).Should().BeFalse();
        await session.DisposeAsync().ConfigureAwait(true);
    }

    [Fact]
    public void EveryMonsterOfTheCatalogue_NamesAWayToArrive()
    {
        using JsonDocument monsters = JsonDocument.Parse(File.ReadAllText(RepositoryPaths.ConfigFile("monsters.json")));

        foreach (JsonElement monster in monsters.RootElement.GetProperty("monsters").EnumerateArray())
        {
            ushort archetype = monster.GetProperty("archetypeId").GetUInt16();
            s_art.TryGetMonster(archetype, out CompiledVectorRig? rig).Should().BeTrue();
            rig!.Arrival.Should().NotBeNull(monster.GetProperty("id").GetString());
        }
    }

    [Fact]
    public void UnknownWayToArrive_IsRefusedWithTheFileName()
    {
        string source = Path.Combine(RepositoryPaths.Root, "resources", "art", "monsters", "wild_slime.cvg.json");
        string broken = Path.Combine(Path.GetTempPath(), $"broken_{Guid.NewGuid():N}.cvg.json");
        File.WriteAllText(broken, File.ReadAllText(source).Replace("\"gather\"", "\"teleport\"", StringComparison.Ordinal));

        Action compile = () => RigCompiler.Compile(broken, "Slime", 1, "#ffffff");

        compile.Should().Throw<InvalidDataException>().WithMessage($"*teleport*{Path.GetFileName(broken)}*");
        File.Delete(broken);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void ReduceMotion_LeavesTheFigureWhereItIs(int way)
    {
        ArrivalStyle still = new(ReduceMotion: true, ReduceFlashes: false, Low: false);
        for (float seconds = 0f; seconds <= 2f; seconds += 0.05f)
        {
            ArrivalSubject subject = Subject(seconds, boss: true);

            ArrivalFrame frame = ArrivalPerformance.Pose((ArrivalKind)way, in subject, in still);

            (frame.Offset, frame.Lift, frame.Sink, frame.Scale).Should().Be((Vector2.Zero, 0f, 0f, Vector2.One));
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void LowQuality_ThrowsNoCellIntoTheAir(int way)
    {
        ArrivalStyle low = new(ReduceMotion: false, ReduceFlashes: false, Low: true);
        ArrivalCell[] buffer = new ArrivalCell[200];
        for (float seconds = 0f; seconds <= 2f; seconds += 0.05f)
        {
            ArrivalSubject subject = Subject(seconds, boss: true);
            ArrivalCells cells = new(buffer);

            ArrivalPerformance.Cells((ArrivalKind)way, in subject, in low, ref cells);

            buffer.Take(cells.Count).Should().OnlyContain(cell => cell.Layer == ArrivalLayer.Ground);
        }
    }

    [Fact]
    public void Phase_ShowsOncePerShare_AlsoWhenHealthGoesUpAndDown()
    {
        BossPhaseWatch watch = new();
        watch.Passes(1UL, 1f, 1f, out _).Should().BeFalse();

        watch.Passes(1UL, 0.69f, 1f, out bool first).Should().BeTrue();
        watch.Passes(1UL, 0.75f, 1f, out _).Should().BeFalse();
        watch.Passes(1UL, 0.60f, 1f, out _).Should().BeFalse();
        watch.Passes(1UL, 0.44f, 1f, out bool second).Should().BeTrue();
        watch.Passes(1UL, 0.80f, 1f, out _).Should().BeFalse();
        watch.Passes(1UL, 0.10f, 1f, out _).Should().BeFalse();

        (first, second).Should().Be((false, true));
    }

    [Fact]
    public void Phase_OfABossFirstSeenUnderAShare_ShowsNothing()
    {
        BossPhaseWatch watch = new();

        watch.Passes(1UL, 0.4f, 1f, out _).Should().BeFalse();
        watch.Passes(1UL, 0.3f, 1f, out _).Should().BeFalse();
    }

    [Fact]
    public void Omen_DependsOnTheTimeLeftOnly_AndIsGoneThreeSecondsAfterTheBossRose()
    {
        ArrivalStyle style = new(ReduceMotion: false, ReduceFlashes: false, Low: false);
        ColorRgba ground = new(160, 140, 90, 255);
        ArrivalCell[] one = new ArrivalCell[200];
        ArrivalCell[] two = new ArrivalCell[200];
        foreach (float left in new[] { 599f, 360f, 120f, 40f, 5f, -1f })
        {
            ArrivalCells first = new(one);
            ArrivalCells again = new(two);
            WorldBossOmen.Cells(left, ground, ColorRgba.White, in style, ref first);
            WorldBossOmen.Cells(left, ground, ColorRgba.White, in style, ref again);

            first.Count.Should().BePositive().And.Be(again.Count).And.BeLessThan(WorldBossOmen.Budget);
            two.Take(again.Count).Should().Equal(one.Take(first.Count));
        }

        foreach (float left in new[] { 601f, -3f, -60f })
        {
            ArrivalCells cells = new(one);
            WorldBossOmen.Cells(left, ground, ColorRgba.White, in style, ref cells);
            cells.Count.Should().Be(0);
        }
    }

    [Fact]
    public void TwelveArrivalsAndABoss_AllocateNothingAndStayUnderTheBudget()
    {
        StillWorld world = new();
        MonsterSpectacle spectacle = new(s_art);
        ImpactPresenter impact = new();
        ImpactFeelOptions feel = new(ScreenShake: true, ReduceFlashes: false, ReduceMotion: false);
        List<RemoteEntityView> remotes = [];
        ushort[] species = [1, 101, 104, 115];
        for (int i = 0; i < 13; i++)
        {
            remotes.Add(Monster((ulong)i + 1, species[i % species.Length], i == 12 ? MonsterRank.Boss : MonsterRank.Normal,
                world.LocalPlayerInterpolatedPosition + new Vector2(40f + (i * 8f), 0f), i == 12 ? 1.45f : 0.3f));
        }

        int most = 0;
        AllocationResult window = AllocationProbe.Measure(300, warmupIterations: 300, _ =>
        {
            spectacle.Collect(world.Figures(), remotes, impact, feel, low: false, 1f / 60f);
            most = Math.Max(most, spectacle.CellsDrawn);
        });

        window.Bytes.Should().Be(0, window.ToString());
        most.Should().BeGreaterThan(40).And.BeLessThanOrEqualTo(SpectacleCells.Budget);
    }

    [Fact]
    public void Phase_IsEnteredAtItsShare_NotOnlyUnderIt()
    {
        BossPhaseWatch watch = new();
        watch.Passes(Id, 100f, 100f, out _);

        watch.Passes(Id, BossPhase.SecondPhaseFraction * 100f, 100f, out bool second).Should().BeTrue();
        watch.Passes(Id, BossEnrage.HealthFraction * 100f, 100f, out bool third).Should().BeTrue();

        (second, third).Should().Be((false, true));
    }

    [Fact]
    public void ArenaBoss_IsWholeInTheWindow_FromEveryEntryTile_AtTheEndOfTheLean()
    {
        const float tile = 32f;
        using JsonDocument monsters = JsonDocument.Parse(File.ReadAllText(RepositoryPaths.ConfigFile("monsters.json")));
        List<string> bosses = [.. Bosses("rift.json"), .. Bosses("tower.json")];
        (int X, int Y)[] entries =
        [
            TowerArenaLayout.GetEntryTile(0),
            .. Enumerable.Range(0, 5).Select(member => RiftArenaLayout.GetEntryTile(0, 0, member)),
        ];
        (int originX, int originY) = TowerArenaLayout.GetEntryTile(0);
        (originX, originY) = (originX - ArenaPlaces.Entry.X, originY - ArenaPlaces.Entry.Y);
        (int riftX, int riftY) = RiftArenaLayout.GetEntryTile(0, 0, 2);
        (riftX, riftY) = (riftX - ArenaPlaces.Entry.X, riftY - ArenaPlaces.Entry.Y);

        bosses.Should().NotBeEmpty();
        foreach (string boss in bosses)
        {
            JsonElement species = monsters.RootElement.GetProperty("monsters").EnumerateArray()
                .Single(monster => monster.GetProperty("id").GetString() == boss);
            s_art.TryGetMonster(species.GetProperty("archetypeId").GetUInt16(), out CompiledVectorRig? rig).Should().BeTrue();

            for (int e = 0; e < entries.Length; e++)
            {
                (int entryX, int entryY) = entries[e];
                (int ox, int oy) = e == 0 ? (originX, originY) : (riftX, riftY);
                Vector2 player = new((entryX + 0.5f) * tile, (entryY + 0.5f) * tile);
                (int bx, int by) = ArenaPlaces.BossTile([new Vector2(entryX - ox + 0.5f, entryY - oy + 0.5f)]);
                RemoteEntityView view = Monster(1UL, 0, MonsterRank.Boss, new Vector2((ox + bx + 0.5f) * tile, (oy + by + 0.5f) * tile), 0.5f);
                Camera2D camera = new(1280f, 720f) { Zoom = 2.40f };
                BossEntranceLean lean = new();
                for (int frame = 0; frame < 60; frame++)
                {
                    camera.Position = player;
                    lean.Apply(camera, player, [view], tile, allowed: true, 1f / 60f);
                }

                float feet = view.Position.Y + view.Radius;
                float head = feet - ActorClipResolver.DrawnHeight(rig!, in view);
                head.Should().BeGreaterThan(camera.Position.Y - 150f, $"the head of {boss} from entry {e}");
                feet.Should().BeLessThan(camera.Position.Y + 150f, $"the feet of {boss} from entry {e}");
            }
        }
    }

    // The vertices of one boss: standing, or arriving and still only told of by the ground.
    private static int VerticesOfABoss(float arrival, ushort weapon)
    {
        ushort archetype;
        using (JsonDocument monsters = JsonDocument.Parse(File.ReadAllText(RepositoryPaths.ConfigFile("monsters.json"))))
        {
            archetype = monsters.RootElement.GetProperty("monsters").EnumerateArray()
                .Single(monster => monster.GetProperty("id").GetString() == "death_knight").GetProperty("archetypeId").GetUInt16();
        }

        StillWorld world = new();
        using HeadlessGeometry geometry = new(1.5f);
        WorldActorRenderer actors = new(s_art, new LootDropTracker());
        ImpactPresenter impact = new();
        RemoteEntityView boss = Monster(Id, archetype, MonsterRank.Boss, world.LocalPlayerInterpolatedPosition, arrival) with { EquippedWeaponId = weapon };
        actors.Spectacle.Collect(world.Figures(), [boss], impact, ImpactFeelOptions.Default, low: false, 1f / 60f);

        actors.DrawRemoteEntity(geometry.Batch, world.Figures(), world, in boss, impact, [], new DrawMoment(ImpactFeelOptions.Default, 0f));

        return geometry.VertexCount;
    }

    private static IEnumerable<string> Bosses(string file)
    {
        using JsonDocument document = JsonDocument.Parse(File.ReadAllText(RepositoryPaths.ConfigFile(file)));
        List<string> found = [];
        Find(document.RootElement, found);
        return found;

        static void Find(JsonElement element, List<string> found)
        {
            if (element.ValueKind == JsonValueKind.Object)
            {
                foreach (JsonProperty property in element.EnumerateObject())
                {
                    if (property.Name == "boss" && property.Value.ValueKind == JsonValueKind.String)
                    {
                        found.Add(property.Value.GetString()!);
                    }

                    Find(property.Value, found);
                }
            }
            else if (element.ValueKind == JsonValueKind.Array)
            {
                foreach (JsonElement item in element.EnumerateArray())
                {
                    Find(item, found);
                }
            }
        }
    }

    private static ArrivalSubject Subject(float seconds, bool boss) => new(
        seconds,
        boss ? 2f : 0.6f,
        boss,
        16f,
        48f,
        new Vector2(0f, -1f),
        Flies: false,
        ColorRgba.White,
        ColorRgba.White,
        new ArrivalGround(new ColorRgba(150, 130, 90, 255), IsWater: false),
        Seed: 7UL);

    private static RemoteEntityView Monster(ulong id, ushort archetype, MonsterRank rank, Vector2 position, float arrival) =>
        new(id, EntityKind.Monster, "m", position, Vector2.Zero, rank == MonsterRank.Boss ? 16f : 8f, 100f, 100f, archetype,
            Rank: rank, ArrivalSeconds: arrival);

    private static RemoteEntityView View(MultiplayerSession session, ulong id) =>
        session.RemoteEntities.Single(entity => entity.NetworkId == id);

    private static EntityEnteredViewEvent Spawn(ulong id, ActorVisualEffectMask effects, byte rank = 0) => new()
    {
        NetworkId = id,
        Kind = EntityKind.Monster,
        ArchetypeId = 1,
        Name = "Slime",
        PositionX = 100f,
        PositionY = 100f,
        Radius = 8f,
        CurrentHealth = 40f,
        MaxHealth = 40f,
        MonsterRank = (MonsterRank)rank,
        VisualEffects = (ushort)effects,
    };
}
