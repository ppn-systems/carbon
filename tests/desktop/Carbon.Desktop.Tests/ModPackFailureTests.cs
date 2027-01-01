// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.IO.Compression;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.App.Abstractions.Configuration;
using Carbon.App.Abstractions.Configuration.Launch;
using Carbon.App.Abstractions.Configuration.Servers;
using Carbon.App.Abstractions.Identity;
using Carbon.App.Abstractions.Localization;
using Carbon.App.Abstractions.Session;
using Carbon.App.Hud.Settings.Mods;
using Carbon.App.VectorArt;
using Carbon.Configuration.Modding;
using Carbon.App.Menu;
using Carbon.App.Menu.ModPacks;
using Carbon.App.Scenes;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.Batching.Camera;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Scenes.Abstractions;
using Carbon.Graphics.Windowing.Abstractions;
using Carbon.Graphics.Windowing.Input;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>A pack the client cannot use is left out and named; the others load.</summary>
[Collection("GameText")]
public sealed class ModPackFailureTests : IDisposable
{
    private readonly string _mods = Path.Combine(Path.GetTempPath(), $"carbon-bad-mods-{Guid.NewGuid():N}");

    public ModPackFailureTests() => this.Pack("sound");

    public void Dispose() => Directory.Delete(_mods, recursive: true);

    private ModChoiceStore Store() => new(new PathOptions(TestMachine.NewPlayerFolder(), TestMachine.FindModsFolder) { ModsDirectory = _mods }, Substitute.For<IWorldSession>(), Substitute.For<IWorldSession>(), static () => { });

    [Theory]
    [InlineData("missing_dependency", ModLeftOutReason.MissingDependency)]
    [InlineData("disabled_dependency", ModLeftOutReason.MissingDependency)]
    [InlineData("broken_manifest", ModLeftOutReason.Broken)]
    [InlineData("broken_archive", ModLeftOutReason.Broken)]
    [InlineData("archive_without_manifest", ModLeftOutReason.NoManifest)]
    [InlineData("same_id_twice", ModLeftOutReason.DuplicateId)]
    [InlineData("cycle", ModLeftOutReason.DependencyCycle)]
    [InlineData("bad_localization", ModLeftOutReason.Broken)]
    [InlineData("bad_art", ModLeftOutReason.Broken)]
    public void Discover_WithABadPackBesideASoundOne_LoadsTheSoundOne(string fault, ModLeftOutReason reason)
    {
        this.Break(fault);

        ModAssetRoots roots = ClientModPacks.Discover(_mods);
        ModChoice choice = new();
        this.Store().Load(choice);

        roots.Mods.Should().ContainSingle().Which.Manifest.Id.Should().Be("sound");
        choice.LeftOut.Should().NotBeEmpty().And.Contain(left => left.Reason == reason);
    }

    [Fact]
    public void Discover_WithUnreadableModsJson_UsesTheDefaults()
    {
        File.WriteAllText(Path.Combine(_mods, ModPackFormat.ToggleFileName), "{ nonsense");

        ModAssetRoots roots = ModAssetRoots.Discover(_mods);

        roots.Mods.Should().ContainSingle().Which.Manifest.Id.Should().Be("sound");
    }

    [Fact]
    public void Refresh_KeepsTheUnsavedChoicesOfThePacksStillThere()
    {
        this.Pack("extra");
        this.Pack("gone");
        ModChoice choice = new();
        this.Store().Load(choice);
        _ = choice.Disable("extra");
        _ = choice.Disable("gone");
        Directory.Delete(Path.Combine(_mods, "gone"), recursive: true);
        this.Pack("arrived");

        this.Store().Refresh(choice);

        choice.IsDirty.Should().BeTrue();
        choice.ToggleDocument().DisabledMods.Should().Equal("extra");
        choice.ToggleDocument().LoadOrder.Should().BeEquivalentTo("sound", "arrived");
    }

    [Fact]
    public async Task ModsPage_NamesThePackLeftOut()
    {
        this.Break("broken_archive");

        await this.WithModsPageAsync((scene, _, _) =>
            scene.Status.Message.Should().Be(GameText.Format("settings.mods_left_out_broken", new TextArg("pack", "junk.zip")))).ConfigureAwait(true);
    }

    [Fact]
    public async Task ModsPage_WhenTheChoicesCannotBeSaved_StaysAndSaysSo()
    {
        string root = Path.Combine(_mods, "off");
        _ = Directory.CreateDirectory(root);
        await File.WriteAllTextAsync(Path.Combine(root, "mod.json"), """{"id":"off","name":"off","version":"1.0.0","enabled":false}""").ConfigureAwait(true);

        await this.WithModsPageAsync((scene, click, leftBack) =>
        {
            click(scene.Page.Board.AvailableEmblemRect(0));
            _ = Directory.CreateDirectory(Path.Combine(_mods, ModPackFormat.ToggleFileName));

            click(scene.Page.DoneButtonBounds);

            leftBack().Should().BeFalse();
            scene.Status.Message.Should().Be(GameText.Get("settings.mods_save_failed"));
            scene.Page.Board.Packs.Available.Count.Should().Be(1, "the list shows what is saved");
        }).ConfigureAwait(true);
    }

    private async Task WithModsPageAsync(Action<ModsScene, Action<RectangleF>, Func<bool>> act)
    {
        _ = GameText.Initialize("en");
        IWorldSession session = QuietWorld.For<IWorldSession>();
        IInputState input = Substitute.For<IInputState>();
        input.Keyboard.Returns(new KeyboardSnapshot(new bool[512], new bool[512]));
        MouseSnapshot mouse = new(Vector2.Zero, Vector2.Zero, Vector2.Zero, new bool[8], new bool[8]);
        input.Mouse.Returns(_ => mouse);
        IGameWindow window = Substitute.For<IGameWindow>();
        window.Width.Returns(1280);
        window.Height.Returns(720);
        window.Input.Returns(input);
        using ISceneDirector director = Substitute.For<ISceneDirector>();
        SceneContext context = new(window, new Camera2D(1280f, 720f), director);
        using MenuFlow flow = new MenuFlowBuilder
        {
            Session = session,
            Options = new DesktopOptions(TestMachine.Paths(), TestMachine.Resources) { Paths = new(TestMachine.NewPlayerFolder(), TestMachine.FindModsFolder) { ModsDirectory = _mods } },
            Camera = new Camera2D(1280f, 720f),
            Accounts = Substitute.For<IRememberedAccountStore>(),
            Servers = ServerDirectory.FromIni(null, "127.0.0.1", 7777),
            Probe = Substitute.For<IServerProbe>(),
        }.Build();
        bool left = false;
        using ModsScene scene = new(flow, () =>
        {
            left = true;
            return new StartScene(flow);
        });
        scene.Enter(context);
        scene.Update(context, 0.016);

        void Click(RectangleF at)
        {
            Vector2 centre = new(at.X + (at.Width * 0.5f), at.Y + (at.Height * 0.5f));
            bool[] down = new bool[8];
            down[(int)MouseButton.Left] = true;
            mouse = new MouseSnapshot(centre, centre, Vector2.Zero, down, new bool[8]);
            scene.Update(context, 0.016);
            mouse = new MouseSnapshot(centre, centre, Vector2.Zero, new bool[8], down);
            scene.Update(context, 0.016);
        }

        act(scene, Click, () => left);
        await session.DisposeAsync().ConfigureAwait(true);
    }

    private void Break(string fault)
    {
        switch (fault)
        {
            case "missing_dependency":
                this.Pack("needy", "\"absent\"");
                this.Pack("needs_needy", "\"needy\"");
                break;
            case "disabled_dependency":
                this.Pack("off");
                this.Pack("needy", "\"off\"");
                ModToggleStore.Save(_mods, new ModToggleDocument { DisabledMods = ["off"] });
                break;
            case "broken_manifest":
                _ = Directory.CreateDirectory(Path.Combine(_mods, "junk"));
                File.WriteAllText(Path.Combine(_mods, "junk", "mod.json"), "{ nonsense");
                break;
            case "broken_archive":
                File.WriteAllText(Path.Combine(_mods, "junk.zip"), "not a zip");
                break;
            case "archive_without_manifest":
                using (ZipArchive zip = ZipFile.Open(Path.Combine(_mods, "bare.zip"), ZipArchiveMode.Create))
                {
                    _ = zip.CreateEntry("readme.txt");
                }

                break;
            case "same_id_twice":
                this.Pack("twin");
                this.Pack("twin", folder: "twin_copy");
                break;
            case "cycle":
                this.Pack("left", "\"right\"");
                this.Pack("right", "\"left\"");
                break;
            case "bad_localization":
                this.Asset("junk", "localization/en.ini", "[unclosed");
                break;
            case "bad_art":
                this.Asset("junk", "art/catalog.cvg.json", "{ nonsense");
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(fault), fault, null);
        }
    }

    private void Asset(string id, string file, string content)
    {
        this.Pack(id);
        string path = Path.Combine(_mods, id, "assets", file);
        _ = Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);
    }

    private void Pack(string id, string dependencies = "", string? folder = null)
    {
        string root = Path.Combine(_mods, folder ?? id);
        _ = Directory.CreateDirectory(root);
        File.WriteAllText(
            Path.Combine(root, "mod.json"),
            $$"""{"id":"{{id}}","name":"{{id}}","version":"1.0.0","dependencies":[{{dependencies}}]}""");
    }
}
