// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Carbon.App.Abstractions.Configuration;
using Carbon.App.Abstractions.Configuration.Servers;
using Carbon.App.Abstractions.Identity;
using Carbon.App.Abstractions.Localization;
using Carbon.App.Abstractions.Session;
using Carbon.App.Abstractions.Singleplayer;
using Carbon.App.Ui.Fonts;
using Carbon.Configuration.Ini;
using Carbon.Contracts.Common.Sidecar;
using Carbon.App.Menu;
using Carbon.App.Scenes;
using Carbon.App.Scenes.Browsing.Servers;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Economy.Rules;
using Carbon.Graphics.Batching.Camera;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.OpenGL.Device;
using Carbon.Graphics.Scenes.Abstractions;
using Carbon.Graphics.Scenes.Transitions;
using Carbon.Graphics.Windowing.Abstractions;
using Carbon.Graphics.Windowing.Input;
using Carbon.Testing;
using NSubstitute;

namespace Carbon.Desktop.Tests;

/// <summary>
/// The only part of <see cref="MenuScreensRecordTests"/> that knows how the menu screens are built: it opens one, sends
/// it keys and clicks, hashes what a frame sends to the headless device and tells where the screen stands. What the tests
/// expect does not depend on it.
/// </summary>
internal sealed partial class MenuRecordStage : IDisposable
{
    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

    private readonly string _dir = Path.Combine(Path.GetTempPath(), $"carbon-record-{Guid.NewGuid():N}");
    private readonly GraphicsDevice _device = new(HeadlessGl.Create());
    private readonly IInputState _input = Substitute.For<IInputState>();
    private readonly ISceneDirector _director = Substitute.For<ISceneDirector>();
    private readonly SpriteBatch _sprites;
    private readonly SceneContext _context;
    private readonly List<string> _calls = [];
    private readonly List<MenuScene> _opened = [];
    private readonly Probe _probe;
    private readonly NamedAudio _sounds = NamedAudio.Create();
    private KeyboardSnapshot _keyboard = new(new bool[512], new bool[512]);
    private MouseSnapshot _mouse = new(Vector2.Zero, Vector2.Zero, Vector2.Zero, new bool[8], new bool[8]);
    private string _changed = "-";

    public MenuRecordStage(int width, int height, int servers, int worlds, bool autoLogin = false, string? forcedQuality = null, bool motion = false)
    {
        _ = Directory.CreateDirectory(_dir);
        this.Scale = width / 1280f;
        _sprites = new SpriteBatch(_device);
        _probe = new Probe(_calls);
        _input.Keyboard.Returns(_ => _keyboard);
        _input.Mouse.Returns(_ => _mouse);
        IGameWindow window = Substitute.For<IGameWindow>();
        window.Width.Returns(width);
        window.Height.Returns(height);
        window.Input.Returns(_input);
        window.Device.Returns(_device);
        _context = new SceneContext(window, new Camera2D(width, height), _director);
        _director.When(d => d.ChangeScene(Arg.Any<IScene>(), Arg.Any<SceneTransitionPayload?>(), Arg.Any<float>()))
            .Do(call => _changed = this.Name(call.Arg<IScene>()));

        this.Session = Substitute.For<IWorldSession>();
        this.Servers = new ServerStore(_calls);
        this.Worlds = new WorldStore(_calls, worlds);
        StringBuilder ini = new();
        for (int i = 0; i < servers; i++)
        {
            _ = ini.Append(CultureInfo.InvariantCulture, $"[server.s{i}]\nname = Realm {i}\nhost = 10.0.0.{i + 1}\nport = 57207\n");
        }

        GameServer[] mine = [new("user_1", "Mine", "10.9.9.9", 57207, IsUserAdded: true)];
        ServerDirectory directory = ServerDirectory.FromIni(IniDocument.Parse(ini.ToString()), "10.0.0.1", 57207, mine, this.Servers);
        this.Flow = new MenuFlowBuilder
        {
            Session = this.Session,
            Options = new DesktopOptions(TestMachine.Paths(), TestMachine.Resources) { Paths = new(TestMachine.NewPlayerFolder(), TestMachine.FindModsFolder) { ModsDirectory = Path.Combine(_dir, "mods") }, View = new() { MenuMotion = motion, GraphicsQualityOverride = forcedQuality }, Server = new() { AutoLogin = autoLogin } },
            Camera = _context.Camera,
            Audio = _sounds.Audio,
            Accounts = Substitute.For<IRememberedAccountStore>(),
            Servers = directory,
            Probe = _probe,
            Worlds = this.Worlds,
            LocalWorld = this.Host = Substitute.For<ILocalWorld>(),
            Files = SettingsFiles.With(files => files.Settings.Settings.General.Language = GameText.Current.Language),
        }.Build();
        // Compiled here: a worker compiles the backdrop's art otherwise, and what a frame holds would depend on whether it
        // had finished.
        _ = this.Flow.Stage.Mods.VectorArt.Value;
        this.Flow.Stage.Ui.EnsureFonts(() => new ScaledFontCache(scale => TestFonts.Bake(
            new GameFontFiles(GameFontFiles.TryFindDirectory(TestMachine.Resources)!).Faces(GameText.Current.Locales[0]), scale)));
    }

    public float Scale { get; }

    public MenuFlow Flow { get; }

    public IWorldSession Session { get; }

    public ILocalWorld Host { get; }

    public ServerStore Servers { get; }

    public WorldStore Worlds { get; }

    public SceneContext Context => _context;

    public List<string> Calls => _calls;

    public void Dispose()
    {
        foreach (MenuScene scene in _opened)
        {
            scene.Dispose();
        }

        this.Flow.Dispose();
        _sprites.Dispose();
        _device.Dispose();
        _sounds.Audio.Dispose();
        _sounds.Dispose();
        _director.Dispose();
        Directory.Delete(_dir, recursive: true);
    }

    public MenuScene Open(string screen) => this.Show(screen == "servers" ? new ServerSelectScene(this.Flow) : new SingleplayerWorldScene(this.Flow));

    public MenuScene Show(MenuScene scene)
    {
        _opened.Add(scene);
        scene.Load(_context);
        scene.Enter(_context);
        this.Frame(scene);
        return scene;
    }

    public void Frame(MenuScene scene, double dt = 1d / 60d)
    {
        scene.Update(_context, dt);
        if (scene is SingleplayerWorldScene worlds)
        {
            // The land beside the form is drawn on a worker: a frame holds the same whenever it ends.
            Eventually.CompletesAsync(worlds.Form.Land.Preview.Running, "the land is drawn").GetAwaiter().GetResult();
        }

        _sounds.Audio.Engine.Update((float)dt);
        scene.Render(_context, _sprites, dt);
        _keyboard = new KeyboardSnapshot(new bool[512], new bool[512]);
        _mouse = new MouseSnapshot(_mouse.Position, _mouse.Position, Vector2.Zero, new bool[8], new bool[8]);
    }

    /// <summary>
    /// Sends one step: a key (<c>Tab</c>, <c>STab</c>, <c>Up</c>, <c>Enter</c> ...), <c>type:text</c>, <c>click:x,y</c>,
    /// <c>dbl:x,y</c>, <c>move:x,y</c> or <c>wheel:n</c>. Points are canvas units.
    /// </summary>
    public void Send(MenuScene scene, string step)
    {
        int colon = step.IndexOf(':', StringComparison.Ordinal);
        string verb = colon < 0 ? step : step[..colon];
        string argument = colon < 0 ? string.Empty : step[(colon + 1)..];
        switch (verb)
        {
            case "type":
                foreach (char c in argument)
                {
                    _input.CharacterReceived += Raise.Event<Action<char>>(c);
                }

                break;
            case "Back":
                _input.EditingKeyTyped += Raise.Event<Action<EditingKeyPress>>(new EditingKeyPress(EditingKey.Backspace));
                break;
            // The drawn seed of a new world, wiped before one is typed.
            case "erase-seed":
                ((SingleplayerWorldScene)scene).SeedField.Text = string.Empty;
                break;
            case "move":
                _mouse = this.Mouse(argument, down: false, wheel: 0f);
                break;
            case "click":
                _mouse = this.Mouse(argument, down: true, wheel: 0f);
                break;
            case "dbl":
                _mouse = this.Mouse(argument, down: true, wheel: 0f);
                this.Frame(scene);
                _mouse = this.Mouse(argument, down: true, wheel: 0f);
                break;
            case "wheel":
                _mouse = new MouseSnapshot(_mouse.Position, _mouse.Position, new Vector2(0f, float.Parse(argument, CultureInfo.InvariantCulture)), new bool[8], new bool[8]);
                break;
            default:
                bool[] keys = new bool[512];
                if (verb == "STab")
                {
                    keys[(int)Key.ShiftLeft] = true;
                    verb = "Tab";
                }

                Key key = verb switch
                {
                    "Esc" => Key.Escape,
                    "KpEnter" => Key.KeypadEnter,
                    _ => Enum.Parse<Key>(verb),
                };
                keys[(int)key] = true;
                _keyboard = new KeyboardSnapshot(keys, new bool[512]);
                break;
        }

        this.Frame(scene);
    }

    /// <summary>The loading screen of the first saved world.</summary>
    public MenuScene Load() => this.Show(new WorldLoadingScene(this.Flow, this.Worlds.List()[0]));

    /// <summary>Waits until the start of the world has ended.</summary>
    public static Task Ended(MenuScene scene) => ((WorldLoadingScene)scene).Start.Running;

    /// <summary>What the loading screen says: whether it failed, with which words, and where the player then plays.</summary>
    public string LoadingState(MenuScene scene)
    {
        WorldLoadingScene loading = (WorldLoadingScene)scene;
        string state = string.Create(
            CultureInfo.InvariantCulture,
            $"failed={loading.HasFailed} error='{loading.ErrorMessage}' local={this.Flow.Entrance.Target.IsOwnWorld} notice='{this.Flow.Entrance.Notice.Take()}' scene={_changed} calls={this.TakeCalls()}");
        _changed = "-";
        return state;
    }

    /// <summary>A digest of the uploads and draw calls of one more frame of <paramref name="scene"/>.</summary>
    public string Picture(MenuScene scene)
    {
        // A new world's seed is drawn by chance; the picture is taken of one that is always the same.
        if (scene is SingleplayerWorldScene { IsCreateMode: true } worlds && worlds.SeedField.Text is { Length: 9 } drawn && drawn.All(char.IsAsciiDigit))
        {
            worlds.SeedField.Text = "123456789";
        }

        scene.Render(_context, _sprites, 0d);
        IReadOnlyList<object> sent = HeadlessGl.CaptureDraws(() => scene.Render(_context, _sprites, 0d));
        using IncrementalHash hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        StringBuilder line = new();
        int draws = 0;
        int vertices = 0;
        for (int i = 0; i < sent.Count; i++)
        {
            line.Clear();
            if (sent[i] is HeadlessGl.Draw draw)
            {
                draws++;
                _ = line.Append(CultureInfo.InvariantCulture, $"d {draw.Mode} {draw.Count} {draw.Start}");
            }
            else if (sent[i] is HeadlessGl.BufferUpload { Target: 0x8893 } indices)
            {
                _ = line.Append("i ").Append(Convert.ToHexString(indices.Bytes));
            }
            else if (sent[i] is HeadlessGl.BufferUpload upload)
            {
                // A geometry batch sends its indices next and its vertices are 12 bytes; a sprite's are 20.
                bool shapes = i + 1 < sent.Count && sent[i + 1] is HeadlessGl.BufferUpload { Target: 0x8893 };
                vertices += AppendVertices(line, upload.Bytes, shapes ? 12 : 20);
            }

            hash.AppendData(Encoding.UTF8.GetBytes(line.ToString()));
        }

        return string.Create(CultureInfo.InvariantCulture, $"draws={draws} vertices={vertices} {Convert.ToHexString(hash.GetHashAndReset())[..16]}");
    }

    /// <summary>Where the screen stands, and what the last steps did to the stores and the director.</summary>
    public string State(MenuScene scene)
    {
        StringBuilder state = new();
        if (scene is ServerSelectScene servers)
        {
            _ = state.Append("page=").Append(ServerPage(servers))
                .Append(" focus=").Append(this.ServerFocus(servers))
                .Append(" question=").Append(servers.IsConfirmingDelete ? "open" : "-")
                .Append(" server=").Append(this.Flow.Entrance.Target.SelectedServer.Name);
        }
        else
        {
            SingleplayerWorldScene worlds = (SingleplayerWorldScene)scene;
            string page = worlds.IsCreateMode ? "Create" : worlds.IsEditMode ? "Edit" : "List";
            LocalWorldEntry? selected = worlds.List.Worlds.Selected;
            _ = state.Append("page=").Append(page)
                .Append(" focus=").Append(WorldFocus(worlds))
                .Append(" question=").Append(worlds.IsConfirmingDelete ? "open" : "-")
                .Append(" world=").Append(selected?.Name ?? "-")
                .Append(" listed=").Append(worlds.Worlds.Count)
                .Append(" search='").Append(worlds.SearchField.Text).Append('\'');
            if (page != "List")
            {
                _ = state.Append(" name='").Append(worlds.NameField.Text)
                    .Append("' seed='").Append(worlds.SeedField.Text)
                    .Append("' mode=").Append(worlds.SelectedGameMode)
                    .Append(" cheats=").Append(worlds.AllowCheatsChecked);
            }
        }

        _ = state.Append(" status='").Append(scene.Status.Message).Append("' scene=").Append(_changed)
            .Append(" calls=").Append(this.TakeCalls());
        _changed = "-";
        return state.ToString();
    }

    public string TakeCalls()
    {
        string calls = _calls.Count == 0 ? "-" : string.Join(';', _calls);
        _calls.Clear();
        return calls;
    }

    public string TakeChanged()
    {
        string changed = _changed;
        _changed = "-";
        return changed;
    }

    private static object? Read(object target, string name)
    {
        Type type = target.GetType();
        return type.GetField(name, Hidden) is { } field ? field.GetValue(target) : type.GetProperty(name, Hidden)!.GetValue(target);
    }

    private static int AppendVertices(StringBuilder line, byte[] bytes, int stride)
    {
        for (int at = 0; at + stride <= bytes.Length; at += stride)
        {
            float x = BitConverter.ToSingle(bytes, at);
            float y = BitConverter.ToSingle(bytes, at + 4);
            uint color = BitConverter.ToUInt32(bytes, at + 8);
            _ = line.Append(CultureInfo.InvariantCulture, $"{x:0.0},{y:0.0},{color:x8}");
            if (stride == 20)
            {
                _ = line.Append(CultureInfo.InvariantCulture, $",{BitConverter.ToSingle(bytes, at + 12):0.0000},{BitConverter.ToSingle(bytes, at + 16):0.0000}");
            }

            _ = line.Append(';');
        }

        return bytes.Length / stride;
    }

    private static string ServerPage(ServerSelectScene scene) =>
        scene.Page == scene.List ? "List"
        : scene.Form.Entry.IsDirect ? "DirectConnect"
        : scene.Form.Entry.TitleKey == "multiplayer.edit" ? "EditServer" : "AddServer";

    private string ServerFocus(ServerSelectScene scene)
    {
        if (scene.Page == scene.Form)
        {
            return scene.Form.Focus.ToString().ToLowerInvariant();
        }

        return scene.List.Focus == ServerStop.List
            ? string.Create(CultureInfo.InvariantCulture, $"row{scene.List.FocusedRow}")
            : scene.List.Focus.ToString().ToLowerInvariant();
    }

    private static string WorldFocus(SingleplayerWorldScene scene) =>
        scene.Page == scene.Form
            ? scene.Form.Focus.ToString().ToLowerInvariant()
            : scene.List.Focus.ToString().ToLowerInvariant();

    private string Name(IScene scene)
    {
        string name = scene.GetType().Name.Replace("Scene", string.Empty, StringComparison.Ordinal);
        if (scene is WorldLoadingScene && Read(scene, "_world") is LocalWorldEntry world)
        {
            name += $"({world.Name})";
        }

        scene.Dispose();
        return name;
    }

    private MouseSnapshot Mouse(string point, bool down, float wheel)
    {
        string[] parts = point.Split(',');
        Vector2 at = new Vector2(float.Parse(parts[0], CultureInfo.InvariantCulture), float.Parse(parts[1], CultureInfo.InvariantCulture)) * this.Scale;
        bool[] buttons = new bool[8];
        buttons[(int)MouseButton.Left] = down;
        return new MouseSnapshot(at, at, new Vector2(0f, wheel), buttons, new bool[8]);
    }

    internal sealed class ServerStore(List<string> calls) : IUserServerStore
    {
        public bool Fails { get; set; }

        public bool Unreadable { get; set; }

        public bool LoadFailed => this.Unreadable;

        public IReadOnlyList<GameServer> Load() => [];

        public void Save(IReadOnlyList<GameServer> servers)
        {
            List<string> names = [];
            foreach (GameServer server in servers)
            {
                names.Add($"{server.Name}@{server.Host}:{server.Port.ToString(CultureInfo.InvariantCulture)}");
            }

            calls.Add($"save[{string.Join(',', names)}]");
            if (this.Fails)
            {
                throw new IOException("disk full");
            }
        }
    }

    internal sealed class WorldStore : ILocalWorldStore
    {
        private readonly List<string> _calls;
        private readonly List<LocalWorldEntry> _worlds = [];
        private int _made;

        public WorldStore(List<string> calls, int count)
        {
            _calls = calls;
            for (int i = 0; i < count; i++)
            {
                _worlds.Add(Entry($"world_{i}", $"World {i}", (ulong)(i + 1) * 7919UL, i % 2 == 1, i % 3 == 1 ? GameMode.Creative : GameMode.Survival));
            }
        }

        public Exception? ListFails { get; set; }

        public Exception? WriteFails { get; set; }

        public IReadOnlyList<LocalWorldEntry> List() => this.ListFails is { } fault ? throw fault : [.. _worlds];

        public LocalWorldEntry Create(
            string name, ulong seed, bool allowCheats = false, GameMode defaultGameMode = GameMode.Survival, WorldRules? rules = null)
        {
            _calls.Add(string.Create(CultureInfo.InvariantCulture, $"create[{name},{seed},{allowCheats},{defaultGameMode}]"));
            this.ThrowOnWrite();
            LocalWorldEntry made = Entry($"made_{_made++}", name, seed, allowCheats, defaultGameMode);
            _worlds.Insert(0, made);
            return made;
        }

        public LocalWorldEntry TouchLastPlayed(string id)
        {
            _calls.Add($"touch[{id}]");
            this.ThrowOnWrite();
            return _worlds.Find(w => w.Id == id)!;
        }

        public LocalWorldEntry Update(
            string id, string newName, bool allowCheats, GameMode? defaultGameMode = null, WorldRules? rules = null)
        {
            _calls.Add(string.Create(CultureInfo.InvariantCulture, $"update[{id},{newName},{allowCheats},{defaultGameMode}]"));
            this.ThrowOnWrite();
            int at = _worlds.FindIndex(w => w.Id == id);
            _worlds[at] = _worlds[at] with { Name = newName, AllowCheats = allowCheats, DefaultGameMode = defaultGameMode ?? _worlds[at].DefaultGameMode };
            return _worlds[at];
        }

        public bool Delete(string id)
        {
            _calls.Add($"delete[{id}]");
            this.ThrowOnWrite();
            return _worlds.RemoveAll(w => w.Id == id) > 0;
        }

        // Local times, so the row shows the same date in every time zone.
        private static LocalWorldEntry Entry(string id, string name, ulong seed, bool cheats, GameMode mode)
        {
            DateTimeOffset when = new(new DateTime(2026, 3, 14, 15, 9, 0, DateTimeKind.Local));
            return new LocalWorldEntry(id, name, seed, when, when, id, id, cheats, CheatsUsed: false, mode);
        }

        private void ThrowOnWrite()
        {
            if (this.WriteFails is { } fault)
            {
                throw fault;
            }
        }
    }

    private sealed class Probe(List<string> calls) : IServerProbe
    {
        public Task<TimeSpan?> ProbeAsync(GameServer server, CancellationToken ct)
        {
            calls.Add($"probe[{server.Host}]");
            return server.Host switch
            {
                "10.0.0.1" => Task.FromResult<TimeSpan?>(TimeSpan.FromMilliseconds(40)),
                "10.0.0.2" => Task.FromResult<TimeSpan?>(null),
                "10.0.0.3" => new TaskCompletionSource<TimeSpan?>().Task,
                _ => Task.FromResult<TimeSpan?>(TimeSpan.FromMilliseconds(200)),
            };
        }
    }
}
