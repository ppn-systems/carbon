// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Contracts.Identity.Profiles;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Configuration.Profiles;
using Carbon.Desktop.Abstractions.Configuration.Servers;
using Carbon.Desktop.Abstractions.Identity;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Menu;
using Carbon.Desktop.Scenes;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Desktop.Ui.Menu.Forms;
using Carbon.Graphics.Batching.Camera;
using Carbon.Graphics.Scenes.Abstractions;
using Carbon.Graphics.Scenes.Director;
using Carbon.Graphics.Scenes.Transitions;
using Carbon.Graphics.Windowing.Abstractions;
using Carbon.Graphics.Windowing.Input;
using Carbon.Testing;
using NSubstitute;
using Nalix.Abstractions.Primitives;
using Silk.NET.Input;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>
/// The join screen with a scripted server, a real account file and hand-made input. Texts are keys
/// (<see cref="KeyLocalizer"/>), so a record does not move with the wording.
/// </summary>
[Collection("GameText")]
public abstract class JoinTestsStage : IDisposable
{
    private protected const string Host = "127.0.0.1";
    private protected const ushort Port = 57207;

    private readonly ILocalizer _previous = GameText.Current;
    private readonly string _dir = Path.Combine(Path.GetTempPath(), $"carbon-join-stage-{Guid.NewGuid():N}");
    private readonly IInputState _input = Substitute.For<IInputState>();
    private readonly ISceneDirector _scenes = Substitute.For<ISceneDirector>();
    private readonly List<IScene> _changes = [];
    private readonly List<IDisposable> _owned = [];
    private readonly FileRememberedAccountStore _file;
    private KeyboardSnapshot _keyboard = new(new bool[512], new bool[512]);
    private MouseSnapshot _mouse = new(Vector2.Zero, Vector2.Zero, Vector2.Zero, new bool[8], new bool[8]);
    private MenuFlow? _flow;

    private protected JoinTestsStage()
    {
        GameText.Current = new KeyLocalizer();
        _file = new FileRememberedAccountStore(Path.Combine(_dir, "account.ini"));
        this.Accounts = new UnwritableStore(_file);
        _input.Keyboard.Returns(_ => _keyboard);
        _input.Mouse.Returns(_ => _mouse);
        IGameWindow window = Substitute.For<IGameWindow>();
        window.Width.Returns(1280);
        window.Height.Returns(720);
        window.Input.Returns(_input);
        _scenes.When(m => m.ChangeScene(Arg.Any<IScene>(), Arg.Any<SceneTransitionPayload?>(), Arg.Any<float>()))
            .Do(call => _changes.Add(call.Arg<IScene>()));
        this.Context = new SceneContext(window, new Camera2D(1280f, 720f), _scenes);
        this.Session.Races.Returns(TestRaces.Synced());
        this.SaveName("kestrel");
    }

    private protected IWorldSession Session { get; } = Substitute.For<IWorldSession>();

    private protected SceneContext Context { get; }

    private protected UnwritableStore Accounts { get; }

    private protected MenuFlow Flow => _flow ??= new MenuFlowBuilder
    {
        Session = this.Session,
        Options = new DesktopOptions(),
        Camera = new Camera2D(1280f, 720f),
        Accounts = this.Accounts,
        Servers = ServerDirectory.FromIni(null, Host, Port),
        Probe = Substitute.For<IServerProbe>(),
        Files = SettingsFiles.At(Path.Combine(_dir, "settings.ini")),
    }.Build();

    private protected IReadOnlyList<IScene> Changes => _changes;

    public void Dispose()
    {
        this.Dispose(true);
        GC.SuppressFinalize(this);
    }

    protected virtual void Dispose(bool disposing)
    {
        if (!disposing)
        {
            return;
        }

        GameText.Current = _previous;
        foreach (IDisposable owned in _owned)
        {
            owned.Dispose();
        }

        foreach (IScene scene in _changes)
        {
            scene.Dispose();
        }

        _flow?.Dispose();
        _scenes.Dispose();
        this.Session.DisposeAsync().AsTask().GetAwaiter().GetResult();
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    private protected void SaveName(string name)
    {
        HeroStore heroes = SettingsFiles.Heroes(Path.Combine(_dir, "settings.ini"));
        heroes.Profile.Name = name;
        heroes.Save(heroes.Profile);
    }

    private protected string SavedName() => SettingsFiles.Heroes(Path.Combine(_dir, "settings.ini")).Profile.Name;

    private protected Bytes32 Remember(string name, byte mark = 7)
    {
        byte[] bytes = new byte[32];
        bytes[0] = mark;
        Bytes32 token = new(bytes);
        _file.Save(new RememberedAccount(name, Host, Port, token, ManualClock.DefaultStart.AddDays(7)));
        return token;
    }

    private protected string AccountOnDisk() =>
        _file.LoadForServer(Host, Port) is { } account ? $"{account.Username}#{account.Token.AsSpan()[0]}" : "-";

    private protected ServerJoinScene Enter()
    {
        ServerJoinScene scene = new(this.Flow);
        _owned.Add(scene);
        scene.Enter(this.Context);
        return scene;
    }

    /// <summary>One frame with no input.</summary>
    private protected void Frame(ServerJoinScene scene) => scene.Update(this.Context, 0.016);

    /// <summary>Frames until no request has an answer waiting, and one more for the layout of the last card.</summary>
    private protected void Settle(ServerJoinScene scene)
    {
        for (int i = 0; i < 8 && scene.PendingTask.IsCompleted; i++)
        {
            this.Frame(scene);
        }

        this.Frame(scene);
    }

    private protected void Press(ServerJoinScene scene, Key key, bool shift = false)
    {
        bool[] current = new bool[512];
        current[(int)key] = true;
        current[(int)Key.ShiftLeft] = shift;
        _keyboard = new KeyboardSnapshot(current, new bool[512]);
        this.Frame(scene);
        _keyboard = new KeyboardSnapshot(new bool[512], new bool[512]);
    }

    private protected void Click(ServerJoinScene scene, Carbon.Graphics.Batching.Common.RectangleF at)
    {
        bool[] down = new bool[8];
        down[(int)MouseButton.Left] = true;
        _mouse = new MouseSnapshot(new Vector2(at.X + (at.Width * 0.5f), at.Y + (at.Height * 0.5f)), Vector2.Zero, Vector2.Zero, down, new bool[8]);
        this.Frame(scene);
        _mouse = new MouseSnapshot(Vector2.Zero, Vector2.Zero, Vector2.Zero, new bool[8], new bool[8]);
    }

    /// <summary>Moves the focus with Tab until it is on <paramref name="target"/>.</summary>
    private protected void TabTo(ServerJoinScene scene, ServerJoinFocus target)
    {
        for (int i = 0; i < 12 && scene.Focus != target; i++)
        {
            this.Press(scene, Key.Tab);
        }

        if (scene.Focus != target)
        {
            throw new InvalidOperationException($"Tab never reached {target}.");
        }
    }

    private protected static void Type(ServerJoinScene scene, string password)
    {
        scene.PasswordField.Text = password;
        if (scene.Mode == ServerJoinMode.Register)
        {
            scene.ConfirmField.Text = password;
        }
    }

    private protected void Probe(string name, ProfileAvailability availability, string message = "", bool reachable = true) =>
        this.Session.CheckProfileStatusAsync(Host, Port, name, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new ProfileStatusOutcome(reachable, availability, message)));

    private protected static Task<AuthenticationOutcome> Answer(AuthenticationStatus status, string reason = "") =>
        Task.FromResult(new AuthenticationOutcome(status, Guid.NewGuid(), reason));

    /// <summary>Everything the screen asked of the server, in order.</summary>
    private protected string Calls()
    {
        IEnumerable<string> calls = this.Session.ReceivedCalls()
            .Select(call => (call.GetMethodInfo().Name, call.GetArguments()))
            .Where(call => !call.Name.StartsWith("get_", StringComparison.Ordinal)
                && !call.Name.StartsWith("add_", StringComparison.Ordinal)
                && call.Name != nameof(IAsyncDisposable.DisposeAsync))
            .Select(call => $"{call.Name.Replace("Async", string.Empty, StringComparison.Ordinal)}({string.Join(',', call.Item2.OfType<string>().Where(a => a != Host))})");
        return string.Join(' ', calls);
    }

    /// <summary>The calls, the account file, the status line (errors marked) and where the player is now.</summary>
    private protected string Outcome(ServerJoinScene scene)
    {
        string status = scene.Status.Message.Length == 0 ? "-" : scene.Status.Message;
        string next = _changes.Count > 0 ? string.Join('+', _changes.Select(s => s.GetType().Name)) : scene.Mode.ToString();
        return $"{this.Calls()} | {this.AccountOnDisk()} | {status} | {next}";
    }

    /// <summary>The account file, whose writes a test can make fail.</summary>
    private protected sealed class UnwritableStore(IRememberedAccountStore file) : IRememberedAccountStore
    {
        public bool FailsToWrite { get; set; }

        public RememberedAccount? Load() => file.Load();

        public RememberedAccount? LoadForServer(string serverHost, ushort serverPort) => file.LoadForServer(serverHost, serverPort);

        public void Save(RememberedAccount account)
        {
            this.Throw();
            file.Save(account);
        }

        public void Clear()
        {
            this.Throw();
            file.Clear();
        }

        public void Clear(string serverHost, ushort serverPort)
        {
            this.Throw();
            file.Clear(serverHost, serverPort);
        }

        private void Throw()
        {
            if (this.FailsToWrite)
            {
                throw new IOException("read only");
            }
        }
    }
}
