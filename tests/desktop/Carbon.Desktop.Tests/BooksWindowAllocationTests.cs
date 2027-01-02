// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Numerics;
using Carbon.Contracts.Adventures.Bounties;
using Carbon.Contracts.Adventures.Bounties.S2C;
using Carbon.Contracts.Adventures.Quests.S2C;
using Carbon.Contracts.Adventures.Rifts;
using Carbon.Contracts.Adventures.Rifts.S2C;
using Carbon.Contracts.Adventures.Towers;
using Carbon.Contracts.Adventures.Towers.S2C;
using Carbon.Contracts.Entities.Pets;
using Carbon.Contracts.Entities.Pets.S2C;
using Carbon.App.Abstractions.Configuration.Launch;
using Carbon.App.Abstractions.Configuration.Profiles;
using Carbon.App.Abstractions.Configuration.Settings;
using Carbon.App.Abstractions.Localization;
using Carbon.App.Abstractions.World.Activities.Runs;
using Carbon.App.Hud.Activities.Bounties;
using Carbon.App.Hud.Activities.Pets;
using Carbon.App.Hud.Activities.Quests;
using Carbon.App.Hud.Activities.Quests.Presentation;
using Carbon.App.Hud.Activities.Quests.Story;
using Carbon.App.Hud.Activities.Rift;
using Carbon.App.Hud.Activities.Tower;
using Carbon.App.Hud.Common.Frames;
using Carbon.App.Hud.Elements;
using Carbon.App.Hud.ItemCells.Cards;
using Carbon.App.Hud.Settings;
using Carbon.App.Networking.Activities;
using Carbon.App.Networking.Configuration;
using Carbon.App.Networking.Session;
using Carbon.Desktop.Tests.Fakes;
using Carbon.App.Ui.Fonts;
using Carbon.App.Ui.Skin;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Atlases;
using Carbon.Graphics.Fonts.Model;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.OpenGL.Device;
using Carbon.Graphics.OpenGL.Textures;
using Carbon.Progression.Quests;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>
/// The quest book, bounty board, tower, rift, pet and settings windows draw a frame nothing changed in without
/// allocating, with the pointer resting on a row.
/// </summary>
[Collection("GameText")]
public sealed class BooksWindowAllocationTests : IDisposable
{
    private const int Width = 1280;
    private const int Height = 720;

    private readonly GraphicsDevice _device = new(HeadlessGl.Create());
    private readonly SpriteBatch _sprites;
    private readonly GeometryBatch _geometry;
    private readonly NineSliceUiSkin _skin;
    private readonly Texture2D _atlasTexture;
    private readonly BitmapFont _font;
    private readonly GameFontSet _fonts;
    private readonly MultiplayerSession _world = new(new ServerOptions(), TestMachine.Paths());
    private readonly string _settingsPath = Path.Combine(Path.GetTempPath(), $"carbon-books-{Guid.NewGuid():N}.ini");

    private readonly ILocalizer _previous = GameText.Current;
    private readonly Localizer _localizer = new(LocaleCatalog.Load(LocaleCatalog.TryFindDirectory(TestMachine.Resources)!));

    public BooksWindowAllocationTests()
    {
        _ = _localizer.SetLanguage("en");
        GameText.Current = _localizer;
        _sprites = new SpriteBatch(_device);
        _geometry = new GeometryBatch(_device);
        _skin = NineSliceUiSkin.Load(_device, TestMachine.Resources);
        _atlasTexture = new Texture2D(_device.Gl, _device.StateCache, 16, 16);
        BitmapFontAtlas atlas = new(_atlasTexture);
        for (char c = ' '; c <= '~'; c++)
        {
            atlas.AddGlyph(new FontGlyph(c, new RectangleF(0f, 0f, 8f, 16f), 0f, 0f, 8f));
        }

        _font = new BitmapFont("test", atlas, new FontMetrics(fontSize: 16f, lineHeight: 20f, baseLine: 16f, spaceWidth: 6f));
        _fonts = new GameFontSet(_font);
        _world.Feature<GameConfigSession>().Apply(ShippedConfig.Catalog("items", "food", "recipes", "monsters", "progression", "quests"));
    }

    public void Dispose()
    {
        GameText.Current = _previous;
        _fonts.Dispose();
        _font.Dispose();
        _atlasTexture.Dispose();
        _skin.Dispose();
        _geometry.Dispose();
        _sprites.Dispose();
        _device.Dispose();
        _world.DisposeAsync().AsTask().GetAwaiter().GetResult();
        File.Delete(_settingsPath);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void QuestBook_WithAHoveredRow_AllocatesNothing(bool duringItsMoment)
    {
        using QuestChangedEvent status = new() { Completed = 3, Accepted = true, Progress = 1, Tracked = true };
        this._world.Parts.Services.Quests.OnStatus(status);
        QuestLog log = new();
        QuestModalWidget widget = new(_world.Quests, _world, _world, new ItemCardFactory(_world, _world));
        RectangleF panel = QuestWindowLayout.Panel(Width, Height);
        RectangleF list = QuestWindowLayout.List(in panel);
        WindowFrame frame = this.Frame(new Vector2(list.X + 20f, list.Y + 12f)) with { AnimTime = 0.5f };
        QuestCatalog catalog = _world.Quests.Catalog;
        QuestPage? page = new QuestPage(
            catalog[duringItsMoment ? 2 : 3], !duringItsMoment, 0UL, PointerDown: false, AskingToSkip: false, default,
            duringItsMoment ? 0.2f : null, default, QuestScenes.ArchetypeOf("elder"), HeroLevel: 1, CanReplay: duringItsMoment);

        this.Allocated(() => widget.Render(in frame, log, 0UL, pointerDown: false, in page)).Should().Be(0L);
    }

    [Theory]
    [InlineData((int)QuestStoryStep.Scene)]
    [InlineData((int)QuestStoryStep.Question)]
    public void QuestBook_TellingItsStory_AllocatesNothing(int step)
    {
        using QuestChangedEvent status = new() { Completed = 3, Accepted = true, Progress = 1, Tracked = true };
        this._world.Parts.Services.Quests.OnStatus(status);
        QuestLog log = new();
        QuestModalWidget widget = new(_world.Quests, _world, _world, new ItemCardFactory(_world, _world));
        QuestDefinition quest = new() { Id = "first_wood", Speaker = "elder", Choice = QuestChoice.FirstEmber };
        if ((QuestStoryStep)step == QuestStoryStep.Scene)
        {
            QuestScenePage[] pages = [new("quest.first_wood.text", QuestScenes.ArchetypeOf("elder"))];
            _ = widget.Story.Tell(pages, QuestStoryOccasion.HandIn, quest, 3, default, default, 1f);
        }
        else
        {
            widget.Story.Ask(quest, 3, default, default, 1f);
            widget.Story.Pick(1);
        }

        RectangleF panel = QuestWindowLayout.Panel(Width, Height);
        RectangleF primary = QuestWindowLayout.Primary(in panel);
        WindowFrame frame = this.Frame(new Vector2(primary.X + 20f, primary.Y + 12f)) with { AnimTime = 0.5f };
        QuestPage? page = new QuestPage(
            _world.Quests.Catalog[3], true, 0UL, PointerDown: false, AskingToSkip: false, default, null, default, 0);

        this.Allocated(() => widget.Render(in frame, log, 0UL, pointerDown: false, in page)).Should().Be(0L);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void BountyBoard_WithAHoveredPoster_AllocatesNothing(bool duringItsMoment)
    {
        using BountyBoardReply status = new()
        {
            DayNumber = 12,
            Contracts =
            [
                new BountyContractWire { SlotIndex = 0, ObjectiveKind = (BountyObjectiveKind)1, RewardGold = 40 },
                new BountyContractWire
                {
                    SlotIndex = 1, ObjectiveKind = (BountyObjectiveKind)1, State = BountySlotState.Completed,
                    TargetId = 101, RequiredCount = 8, CurrentCount = 8, RewardGold = 90,
                },
            ],
            DailyTurnsUsed = 3,
            MaxDailyTurns = 10,
        };
        this._world.Parts.Services.Bounties.OnStatus(status);
        BountyBoardModalWidget widget = new(_world, _world, _world.Bounties);
        RectangleF panel = BountyBoardLayout.Panel(Width, Height);
        RectangleF poster = BountyBoardLayout.Poster(in panel, 1);
        WindowFrame frame = this.Frame(new Vector2(poster.X + 20f, poster.Y + 20f)) with { AnimTime = 0.5f };
        BountyBoardView board = _world.Bounties.Board;
        BountyPage page = BountyPage.Of(in board, new BountyChoice(), new BountyHandIn());
        if (duringItsMoment)
        {
            page = page with { Pane = BountyPaneKind.Paid, Button = null };
        }

        this.Allocated(() => widget.Render(in frame, in page, default, paidSince: 0.2f, pointerDown: false)).Should().Be(0L);
    }

    [Fact]
    public void Tower_WithAHoveredCell_AllocatesNothing()
    {
        using TowerChangedEvent status = new()
        {
            IsReply = true,
            HighestFloor = 12,
            LimitSeconds = 180,
            Gold = 120,
            Heights = [new TowerHeightWire { FromFloor = 1, Gold = 2, ChestGold = 12, Picks = 2, Items = 2, SureGems = 1 }],
            ChestItems = [new TowerItemWire { ItemId = 1, Count = 1 }, new TowerItemWire { ItemId = 1, Count = 1 }],
            Items = [new TowerItemWire { ItemId = 1, Count = 3 }],
        };
        _world.Feature<TowerSession>().OnStatus(status);
        TowerModalWidget widget = new(_world.Tower, _world, _world, new ItemCardFactory(_world, _world));
        RectangleF panel = TowerWindowLayout.Panel(Width, Height);
        RectangleF chest = TowerWindowLayout.Chest(in panel);
        WindowFrame frame = this.Frame(TowerWindowLayout.Cell(in chest, TowerWindowLayout.CellsTop, 0).Center);

        this.Allocated(() => widget.Render(in frame, pointerDown: false)).Should().Be(0L);
    }

    [Fact]
    public void Rift_WithTheOffer_AllocatesNothing()
    {
        using RiftChangedEvent offer = Offer();
        _world.Feature<RiftSession>().OnStatus(offer);
        RiftModalWidget widget = new(_world.Rift, _world, new ItemCardFactory(_world, _world));
        RectangleF panel = RiftWindowLayout.Panel(Width, Height);
        RectangleF member = RiftWindowLayout.Member(in panel, 1);
        WindowFrame frame = this.Frame(new Vector2(member.X + 20f, member.Y + 8f));

        _world.Rift.View.Phase.Should().Be(RiftPhase.Offer);
        this.Allocated(() => widget.Render(in frame, 1, pointerDown: false)).Should().Be(0L);
    }

    [Fact]
    public void Rift_AtTheKeeper_AllocatesNothing()
    {
        using RiftChangedEvent limits = new() { MaxTier = 5, BestTier = 4, RewardsToday = 1, IsReply = true };
        _world.Feature<RiftSession>().OnStatus(limits);
        RiftModalWidget widget = new(_world.Rift, _world, new ItemCardFactory(_world, _world));
        widget.ReadWhoGoes(null, "An", "skyhaven");
        RectangleF panel = RiftWindowLayout.Panel(Width, Height);
        WindowFrame frame = this.Frame(new Vector2(panel.X + 40f, panel.Y + 160f));

        (_world.Rift.View.Phase, _world.Rift.View.HasProgress).Should().Be((RiftPhase.None, true));
        this.Allocated(() => widget.Render(in frame, 5, pointerDown: false)).Should().Be(0L);
    }

    [Fact]
    public void Rift_WithTheOfferForOne_AllocatesNothing()
    {
        using RiftChangedEvent offer = new()
        {
            Phase = RiftPhase.Offer,
            Tier = 1,
            MaxTier = 1,
            SecondsLeft = 30,
            MemberCount = 1,
            Member0 = "An",
            FirstModifier = RiftModifier.Vampiric,
            SecondModifier = RiftModifier.Swift,
        };
        _world.Feature<RiftSession>().OnStatus(offer);
        RiftModalWidget widget = new(_world.Rift, _world, new ItemCardFactory(_world, _world));
        RectangleF panel = RiftWindowLayout.Panel(Width, Height);
        WindowFrame frame = this.Frame(new Vector2(panel.X + 40f, panel.Y + 130f));

        this.Allocated(() => widget.Render(in frame, 1, pointerDown: false)).Should().Be(0L);
    }

    [Fact]
    public void Rift_WithTheRewardOfAClearedRun_AllocatesNothing()
    {
        using RiftChangedEvent offer = Offer();
        using RiftChangedEvent run = new() { Phase = RiftPhase.Run, Room = 1, MemberCount = 2, Member0 = "An", Member1 = "Binh" };
        using RiftChangedEvent end = new() { Phase = RiftPhase.Ended, EndReason = RiftEndReason.Completed, Gold = 195, Shards = 5, Scrolls = 1 };
        _world.Feature<RiftSession>().OnStatus(offer);
        _world.Feature<RiftSession>().OnStatus(run);
        _world.Feature<RiftSession>().OnStatus(end);
        RiftModalWidget widget = new(_world.Rift, _world, new ItemCardFactory(_world, _world));
        RectangleF panel = RiftWindowLayout.Panel(Width, Height);
        RectangleF reward = RiftWindowLayout.Reward(in panel);
        WindowFrame frame = this.Frame(new Vector2(panel.X + 8f, reward.Center.Y));

        (_world.Rift.View.Phase, _world.Rift.View.Shards).Should().Be((RiftPhase.Ended, 5));
        this.Allocated(() => widget.Render(in frame, 1, pointerDown: false)).Should().Be(0L);
    }

    [Fact]
    public void Pets_WithAHoveredRow_AllocatesNothing()
    {
        using PetsChangedEvent status = new()
        {
            Presence = PetPresence.Following,
            ActiveSlot = 0,
            Pets = new PetWire[]
            {
                new() { Species = 101, Trait = (PetTrait)1, Level = 2, Experience = 0, ExperienceToNext = 80, Fullness = 100, Health = 90 },
                new() { Species = 103, Trait = (PetTrait)4, Level = 11, Experience = 5, ExperienceToNext = 440, Fullness = 40, Health = 90 },
            },
        };
        this._world.Parts.Services.Pets.OnStatus(status);
        PetModalWidget widget = new(new HudSurface(new HudState(), PlayerFiles.InMemory(), null!), new ManualClock(), _world.Pets, _world, _world);
        PetChoice choice = new(new ManualClock());
        choice.Open(_world.Pets.View);
        RectangleF cell = PetWindowLayout.For(Width, Height).Cell(1);
        WindowFrame frame = this.Frame(cell.Center);

        this.Allocated(() => widget.Render(in frame, choice, pointerDown: false))
            .Should().Be(0L);

        // A meal: the server's next word starts the moment, and frames in the middle of it are measured.
        widget.Render(in frame, choice, pointerDown: false);
        status.Result = PetResult.Fed;
        PetWire[] pets = status.Pets.ToArray();
        pets[1].Fullness = 70;
        status.Pets = pets;
        this._world.Parts.Services.Pets.OnStatus(status);
        widget.Render(in frame, choice, pointerDown: false);
        WindowFrame later = frame with { AnimTime = frame.AnimTime + (PetMoments.FedSeconds * 0.5f) };
        this.Allocated(() => widget.Render(in later, choice, pointerDown: false)).Should().Be(0L);
        widget.Moments.Result.Should().Be(PetResult.Fed);

        // A level: its ring is drawn only then.
        status.Result = PetResult.LevelUp;
        pets = status.Pets.ToArray();
        pets[1].Level = 12;
        status.Pets = pets;
        this._world.Parts.Services.Pets.OnStatus(status);
        widget.Render(in frame, choice, pointerDown: false);
        widget.Moments.Result.Should().Be(PetResult.LevelUp);
        WindowFrame ringing = frame with { AnimTime = frame.AnimTime + (PetMoments.LevelSeconds * 0.5f) };
        this.Allocated(() => widget.Render(in ringing, choice, pointerDown: false)).Should().Be(0L);
        widget.Moments.Result.Should().Be(PetResult.LevelUp);
    }

    [Fact]
    public void Pets_WithAnEmptyStable_AllocatesNothing()
    {
        using PetsChangedEvent status = new() { Presence = PetPresence.None, ActiveSlot = byte.MaxValue };
        this._world.Parts.Services.Pets.OnStatus(status);
        PetModalWidget widget = new(new HudSurface(new HudState(), PlayerFiles.InMemory(), null!), new ManualClock(), _world.Pets, _world, _world);
        PetChoice choice = new(new ManualClock());
        choice.Open(_world.Pets.View);
        WindowFrame frame = this.Frame(Vector2.Zero);

        this.Allocated(() => widget.Render(in frame, choice, pointerDown: false)).Should().Be(0L);
    }

    [Theory]
    [InlineData(SettingsPage.Options)]
    [InlineData(SettingsPage.Audio)]
    [InlineData(SettingsPage.Controls)]
    [InlineData(SettingsPage.Menu)]
    public void Settings_WithAHoveredRow_AllocatesNothing(SettingsPage page)
    {
        SettingsModalWidget widget = new(new UiSettingsStore(_settingsPath));
        widget.SelectTab(page);
        (float ox, float oy, _, _) = SettingsModalLayout.Frame(page, Width, Height);
        Vector2 mouse = new(ox + 60f, oy + 100f);
        SettingsModalContext context = new(InWorld: true);

        this.Allocated(() =>
        {
            _sprites.Begin(DepthSortMode.Immediate);
            widget.DrawSkin(_sprites, _skin, Width, Height, mouse, context);
            widget.DrawText(_sprites, _font, Width, Height, context);
            _sprites.End();
        }).Should().Be(0L);
    }

    // A card opens its own sprite batches and only after its fade, so a frame at time zero never shows a batch left open.
    [Fact]
    public void RewardCard_FadedIn_IsDrawnOutsideTheWindowsBatches()
    {
        using TowerChangedEvent status = new()
        {
            IsReply = true,
            HighestFloor = 12,
            LimitSeconds = 180,
            Gold = 120,
            Heights = [new TowerHeightWire { FromFloor = 1, Gold = 2, ChestGold = 12, Picks = 2, Items = 2, SureGems = 1 }],
            ChestItems = [new TowerItemWire { ItemId = 1, Count = 1 }, new TowerItemWire { ItemId = 1, Count = 1 }],
            Items = [new TowerItemWire { ItemId = 1, Count = 3 }],
        };
        _world.Feature<TowerSession>().OnStatus(status);
        TowerModalWidget widget = new(_world.Tower, _world, _world, new ItemCardFactory(_world, _world));
        RectangleF panel = TowerWindowLayout.Panel(Width, Height);
        RectangleF waiting = TowerWindowLayout.Waiting(in panel);
        Vector2 mouse = TowerWindowLayout.Cell(in waiting, TowerWindowLayout.WaitingTop, 0).Center;

        for (float time = 0f; time < 1f; time += 0.1f)
        {
            WindowFrame frame = this.Frame(mouse) with { AnimTime = time };
            widget.Render(in frame, pointerDown: false);
        }
    }

    private static RiftChangedEvent Offer() =>
        new() { Phase = RiftPhase.Offer, Tier = 1, MaxTier = 1, SecondsLeft = 30, MemberCount = 2, Member0 = "An", Member1 = "Binh", AgreedMask = 1 };

    private WindowFrame Frame(Vector2 mouse) =>
        new(null, _sprites, _geometry, _skin, _fonts, Matrix4x4.Identity, Matrix4x4.Identity, Width, Height, mouse, 0f, 1f);

    // What 50 frames allocate once the window is in steady state.
    private long Allocated(Action frame) => AllocationProbe.Measure(50, warmupIterations: 50, _ => frame()).Bytes;
}
