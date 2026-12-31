// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Contracts.Identity.Characters;
using Carbon.Desktop.Abstractions.Identity;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Singleplayer;
using Carbon.Desktop.Abstractions.Singleplayer.Storage;
using Carbon.Desktop.Scenes;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Testing;
using FluentAssertions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>
/// What the server list, the world list and the loading screen draw and do. <c>TestData/menu-screens.txt</c> holds the
/// expected report: a digest of what one frame sends to the device for each state, where each key and click leads, and how
/// each start of a local world ends.
/// </summary>
[Collection("GameText")]
public sealed partial class MenuScreensRecordTests : IDisposable
{
    private const string Refused = "The realm is closed.";

    private const string LongRefusal =
        "The realm is closed for a long maintenance window tonight and will open again only after every one of the worlds has been saved and checked by the wardens.";

    private static readonly string s_expected = Path.Combine(
        RepositoryPaths.Root, "tests", "desktop", "Carbon.Desktop.Tests", "TestData", "menu-screens.txt");

    public void Dispose() => _ = Abstractions.Localization.GameText.Initialize("en");

    [Theory]
    [InlineData("en", 1280, 720)]
    [InlineData("en", 1920, 1080)]
    [InlineData("vi", 1280, 720)]
    [InlineData("vi", 1920, 1080)]
    public void ServerList_DrawsWhatItDrew(string language, int width, int height)
    {
        StringBuilder report = new();
        void Shot(string name, int servers, params string[] steps) => this.Picture(report, "servers", language, width, height, name, servers, 0, steps);

        Shot("short", 2);
        Shot("scrolled", 12, "wheel:-1", "wheel:-1");
        Shot("hover", 2, "move:640,192");
        for (int tabs = 1; tabs <= 8; tabs++)
        {
            Shot($"own focus {tabs}", 2, ["click:640,260", .. Enumerable.Repeat("Tab", tabs)]);
        }

        Shot("shipped focus 3", 2, "Tab", "Tab", "Tab");
        Shot("question", 2, "click:640,260", "click:556,663");
        Shot("question delete focused", 2, "click:640,260", "click:556,663", "Tab");
        foreach ((string form, string[] open) in new[]
        {
            ("direct", new[] { "click:640,622" }),
            ("add", ["click:864,622"]),
            ("edit", ["click:640,260", "click:388,663"]),
        })
        {
            for (int tabs = 0; tabs < 4; tabs++)
            {
                Shot($"{form} {tabs}", 2, [.. open, .. Enumerable.Repeat("Tab", tabs)]);
            }
        }

        Shot("add refused", 2, "click:864,622", "type:x", "Tab", "type:bad address", "Enter");
        Check($"pictures servers {language} {width}", report);
    }

    [Theory]
    [InlineData("en", 1280, 720)]
    [InlineData("en", 1920, 1080)]
    [InlineData("vi", 1280, 720)]
    [InlineData("vi", 1920, 1080)]
    public void WorldList_DrawsWhatItDrew(string language, int width, int height)
    {
        StringBuilder report = new();
        void Shot(string name, int worlds, params string[] steps) => this.Picture(report, "worlds", language, width, height, name, 2, worlds, steps);

        Shot("empty", 0);
        Shot("short", 3);
        Shot("scrolled", 12, "wheel:-1", "wheel:-1");
        Shot("hover", 3, "move:640,240");
        Shot("hover play", 3, "move:972,155");
        for (int tabs = 1; tabs <= 8; tabs++)
        {
            Shot($"focus {tabs}", 3, [.. Enumerable.Repeat("Tab", tabs)]);
        }

        Shot("search", 3, "click:640,73", "type:world 1");
        Shot("search none", 3, "click:640,73", "type:zzz");
        Shot("question", 3, "click:457,665");
        Shot("question delete focused", 3, "click:457,665", "Tab");
        foreach ((string form, string[] open) in new[]
        {
            ("create", new[] { "click:823,624" }),
            ("recreate", ["click:640,239", "click:578,665"]),
            ("edit", ["click:365,665"]),
            ("edit cheats", ["click:640,239", "click:365,665"]),
        })
        {
            for (int tabs = 0; tabs < 6; tabs++)
            {
                Shot($"{form} {tabs}", 3, [.. open, .. Enumerable.Repeat("Tab", tabs)]);
            }
        }

        Check($"pictures worlds {language} {width}", report);
    }

    [Theory]
    [InlineData("en", 1280, 720)]
    [InlineData("en", 1920, 1080)]
    [InlineData("vi", 1280, 720)]
    [InlineData("vi", 1920, 1080)]
    public void LoadingScreen_DrawsWhatItDrew(string language, int width, int height)
    {
        StringBuilder report = new();
        foreach ((string name, Held held, string? words, int frames) in new[]
        {
            ("starting 1", Held.Host, null, 1),
            ("starting 8", Held.Host, null, 8),
            ("starting 200", Held.Host, null, 200),
            ("authenticating 12", Held.Login, null, 12),
            ("entering 12", Held.Hero, null, 12),
            ("finalizing 1", Held.None, null, 1),
            ("finalizing 200", Held.None, null, 200),
            ("failed one line", Held.None, Refused, 2),
            ("failed two lines", Held.None, LongRefusal, 2),
        })
        {
            LoadingShot(report, name, (language, width, height), held, words, frames);
        }

        Check($"pictures loading {language} {width}", report);
    }

    private static void LoadingShot(
        StringBuilder report, string name, (string Language, int Width, int Height) window, Held held, string? refusal, int frames)
    {
        using MenuRecordStage stage = Stage(window.Language, window.Width, window.Height);
        Arrange(stage, held, refusal, CancellationToken.None);
        MenuScene scene = stage.Load();
        for (int i = 0; i < frames; i++)
        {
            stage.Frame(scene);
        }

        _ = report.Append(name).Append(": ").AppendLine(stage.Picture(scene));
    }

    [Theory]
    [MemberData(nameof(ServerCases))]
    public void ServerList_DoesWhatItDid(string name, string[] steps)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(steps);
        using MenuRecordStage stage = Stage();
        stage.Servers.Fails = name.Contains("save fails", StringComparison.Ordinal);
        stage.Servers.Unreadable = name.Contains("unreadable", StringComparison.Ordinal);
        Play(stage, "servers", name, steps);
    }

    public static TheoryData<string, string[]> ServerCases() => new()
    {
        { "server tab ring shipped", ["Tab", "Tab", "Tab", "Tab", "Tab", "Tab", "STab", "STab"] },
        { "server tab ring own", ["click:640,260", "Tab", "Tab", "Tab", "Tab", "Tab", "Tab", "Tab", "Tab", "STab", "STab"] },
        { "server arrows", ["Down", "Down", "Down", "Down", "Up", "Up", "Tab", "Down", "Tab", "Up"] },
        { "server enter on row", ["Down", "Enter"] },
        { "server space on row", ["Space"] },
        { "server keypad enter on back", ["Up", "KpEnter"] },
        { "server space on back", ["Up", "Space"] },
        { "server escape", ["Esc"] },
        { "server click back", ["click:892,663"] },
        { "server click join", ["click:416,622"] },
        { "server click row then join", ["click:640,192", "click:416,622"] },
        { "server double click row", ["dbl:640,192"] },
        { "server click beside rows", ["click:100,192"] },
        { "server enter on join", ["Tab", "Enter"] },
        { "server space on direct", ["Tab", "Tab", "Space", "Esc"] },
        { "server enter on add", ["Tab", "Tab", "Tab", "Enter", "Esc"] },
        { "server enter on edit", ["click:640,260", "Tab", "Tab", "Tab", "Tab", "Enter", "Esc"] },
        { "server enter on refresh", ["Tab", "Tab", "Tab", "Tab", "Enter"] },
        { "server click refresh", ["click:724,663"] },
        { "server edit and delete shipped", ["click:388,663", "click:556,663"] },
        { "server delete cancel by escape", ["click:640,260", "click:556,663", "Esc"] },
        { "server delete cancel by enter", ["click:640,260", "click:556,663", "Enter"] },
        { "server delete confirm by keys", ["click:640,260", "click:556,663", "Tab", "Enter", "Tab"] },
        { "server delete confirm save fails", ["click:640,260", "click:556,663", "Right", "Space"] },
        { "server delete keeps rows deaf", ["click:640,260", "click:556,663", "click:640,124", "Down", "Esc"] },
        { "server delete from the tab stop", ["click:640,260", "Tab", "Tab", "Tab", "Tab", "Tab", "Enter", "Left", "Enter"] },
        { "server direct typed", ["click:640,622", "Back", "Back", "Back", "Back", "Back", "type:1234", "Enter"] },
        { "server direct listed", ["click:640,622", "click:513,640"] },
        { "server direct refused", ["click:640,622", "type:  no", "Enter", "Esc"] },
        { "server direct tab", ["click:640,622", "Tab", "Tab", "Tab", "Tab", "STab", "Space"] },
        { "server add saved", ["click:864,622", "type:Home", "Tab", "type:10.1.1.1:9", "Enter"] },
        { "server add no name", ["click:864,622", "click:640,246", "type:10.1.1.2", "click:513,640"] },
        { "server add save fails", ["click:864,622", "Tab", "type:10.1.1.3", "Tab", "Enter"] },
        { "server add space on save", ["click:864,622", "Tab", "type:10.1.1.4", "Tab", "Space"] },
        { "server add enter on cancel", ["click:864,622", "type:x", "Tab", "Tab", "Tab", "Enter"] },
        { "server add click cancel", ["click:864,622", "click:773,640"] },
        { "server edit saved", ["click:640,260", "click:388,663", "type:2", "Enter"] },
        { "server unreadable list", ["Down"] },
    };

    [Theory]
    [MemberData(nameof(WorldCases))]
    public void WorldList_DoesWhatItDid(string name, string[] steps)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(steps);
        using MenuRecordStage stage = Stage(worlds: name.Contains("empty", StringComparison.Ordinal) ? 0 : name.Contains("many", StringComparison.Ordinal) ? 12 : 3);
        stage.Worlds.ListFails = name.Contains("unreadable", StringComparison.Ordinal) ? new IOException("gone") : null;
        stage.Worlds.WriteFails = name.Contains("in use", StringComparison.Ordinal)
            ? new LocalWorldInUseException("open")
            : name.Contains("write fails", StringComparison.Ordinal) ? new UnauthorizedAccessException("no") : null;
        Play(stage, "worlds", name, steps);
    }

    public static TheoryData<string, string[]> WorldCases() => new()
    {
        { "world tab ring", ["Tab", "Tab", "Tab", "Tab", "Tab", "Tab", "Tab", "Tab", "STab", "STab", "STab"] },
        { "world tab ring empty", ["Tab", "Tab", "Tab", "Tab", "STab"] },
        { "world arrows", ["Down", "Down", "Down", "Up", "Tab", "Down"] },
        { "world arrows in search", ["click:640,73", "Down", "Tab", "Down"] },
        { "world enter on list", ["Down", "Enter"] },
        { "world keypad enter on list", ["KpEnter"] },
        { "world space on list", ["Space"] },
        { "world enter on empty list", ["Enter"] },
        { "world space on empty list", ["Space"] },
        { "world empty buttons", ["click:457,624", "click:365,665", "click:457,665", "click:578,665", "click:640,424"] },
        { "world escape", ["Esc"] },
        { "world click back", ["click:914,665"] },
        { "world space on back", ["STab", "STab", "Space"] },
        { "world click play", ["click:640,239", "click:457,624"] },
        { "world space on play", ["Tab", "Space"] },
        { "world double click", ["dbl:640,239"] },
        { "world click play mark", ["click:972,155"] },
        { "world click play mark unchosen", ["click:972,239"] },
        { "world enter on create", ["Tab", "Tab", "Enter", "Esc"] },
        { "world enter on edit", ["Tab", "Tab", "Tab", "Enter", "Esc"] },
        { "world space on delete", ["Tab", "Tab", "Tab", "Tab", "Space", "Esc"] },
        { "world enter on recreate", ["Tab", "Tab", "Tab", "Tab", "Tab", "Enter", "Esc"] },
        { "world wheel many", ["wheel:-1", "click:640,155", "wheel:1", "Up", "Up"] },
        { "world search", ["click:640,73", "type:world 2", "Enter", "Space", "Back", "Back", "type:zzz", "Tab", "Tab"] },
        { "world typed without focus", ["type:1", "Back"] },
        { "world search by seed", ["click:640,73", "type:15838", "click:640,155"] },
        { "world delete confirm", ["Down", "click:457,665", "Tab", "Enter"] },
        { "world delete confirm in use", ["click:457,665", "Tab", "Enter"] },
        { "world delete confirm write fails", ["click:457,665", "Right", "Enter"] },
        { "world delete cancel", ["click:457,665", "Enter", "click:457,665", "Esc"] },
        { "world delete deaf", ["click:457,665", "click:640,239", "Down", "Esc"] },
        { "world create defaults", ["click:823,624", "Enter"] },
        { "world create typed", ["click:823,624", "type: two", "Tab", "erase-seed", "type:abc", "Tab", "Tab", "Right", "Tab", "Space", "Tab", "Tab", "Enter"] },
        { "world create mode by keys", ["click:823,624", "Tab", "Tab", "Tab", "Space", "Enter", "Left", "Right", "Tab", "Enter", "Enter"] },
        { "world create mode clicked", ["click:823,624", "click:456,281", "click:456,335", "click:329,640"] },
        { "world create cancel by keys", ["click:823,624", "Tab", "Tab", "Tab", "Tab", "Tab", "Tab", "Tab", "Space"] },
        { "world create click cancel", ["click:823,624", "click:589,640"] },
        { "world create write fails", ["click:823,624", "Enter", "Esc"] },
        { "world create after search", ["click:640,73", "type:zzz", "click:823,624", "Enter"] },
        { "world create empty name", ["click:640,424", "Back", "Back", "Back", "Back", "Back", "Back", "Back", "Back", "Back", "Back", "Back", "Back", "Enter"] },
        { "world create ring", ["click:823,624", "Tab", "Tab", "Tab", "Tab", "Tab", "Tab", "Tab", "Tab", "STab"] },
        { "world edit ring cheats off", ["click:365,665", "Tab", "Tab", "Tab", "Tab", "Tab", "STab"] },
        { "world edit ring cheats on", ["click:640,239", "click:365,665", "Tab", "Tab", "Tab", "Tab", "Tab", "Tab"] },
        { "world edit mode locked", ["click:365,665", "click:640,255", "Tab", "Space", "Tab", "Right"] },
        { "world edit mode unlocked then locked", ["click:365,665", "click:640,253", "Tab", "Tab", "STab", "STab", "Space", "STab", "Right", "Tab", "Space", "Tab", "Enter"] },
        { "world edit saved", ["click:640,239", "click:365,665", "type: new", "Enter"] },
        { "world edit write fails", ["click:365,665", "type:x", "Enter"] },
        { "world edit enter on cheats", ["click:365,665", "Tab", "Enter", "Tab", "Tab", "Enter"] },
        { "world recreate", ["click:640,239", "click:578,665", "Enter"] },
        { "world unreadable", ["Down", "Enter", "Esc"] },
    };

    [Theory]
    [InlineData("starts")]
    [InlineData("hero refused")]
    [InlineData("sign in refused")]
    [InlineData("last played not written")]
    [InlineData("world in use")]
    [InlineData("world outdated")]
    [InlineData("host missing")]
    [InlineData("host fails")]
    [InlineData("cancel starting")]
    [InlineData("cancel leaving")]
    [InlineData("cancel signing in")]
    [InlineData("cancel entering")]
    public async Task LocalWorld_StartsAsItDid(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        using MenuRecordStage stage = Stage();
        using CancellationTokenSource gate = new();
        Held held = name switch
        {
            "cancel starting" => Held.Host,
            "cancel signing in" => Held.Login,
            "cancel entering" => Held.Hero,
            _ => Held.None,
        };
        Arrange(stage, held, name == "hero refused" ? Refused : null, gate.Token);
        Exception? fault = name switch
        {
            "world in use" => new LocalWorldInUseException("open"),
            "world outdated" => new LocalWorldOutdatedException("old"),
            "host missing" => new FileNotFoundException("no host"),
            "host fails" => new InvalidOperationException("crashed"),
            _ => null,
        };
        if (fault is not null)
        {
            stage.Host.StartAsync(Arg.Any<LocalWorldEntry>(), Arg.Any<CancellationToken>()).ThrowsAsync(fault);
        }

        if (name == "sign in refused")
        {
            stage.Session.LoginAsync(default!, default, default!, default!, default).ReturnsForAnyArgs(call =>
            {
                stage.Calls.Add("login");
                return Task.FromResult(new AuthenticationOutcome(AuthenticationStatus.InvalidCredentials));
            });
        }

        if (name == "last played not written")
        {
            stage.Worlds.WriteFails = new IOException("disk full");
        }

        TaskCompletionSource signingOut = new(TaskCreationOptions.RunContinuationsAsynchronously);
        if (name == "cancel leaving")
        {
            stage.Flow.Entrance.EndSignIn(signingOut.Task);
        }

        MenuScene scene = stage.Load();
        StringBuilder report = new();
        if (name.StartsWith("cancel", StringComparison.Ordinal))
        {
            _ = report.Append("before: ").AppendLine(stage.TakeCalls());
            scene.Leave(stage.Context);
        }

        await Eventually.CompletesAsync(MenuRecordStage.Ended(scene), "the loading screen ends its work").ConfigureAwait(true);
        stage.Frame(scene);
        _ = report.AppendLine(stage.LoadingState(scene));
        for (int i = 0; i < 120; i++)
        {
            stage.Frame(scene);
        }

        _ = report.Append("later scene=").AppendLine(stage.TakeChanged());
        if (name.StartsWith("cancel", StringComparison.Ordinal))
        {
            signingOut.SetResult();
        }

        Check($"start {name}", report);
    }

    private void Picture(StringBuilder report, string screen, string language, int width, int height, string name, int servers, int worlds, string[] steps)
    {
        using MenuRecordStage stage = Stage(language, width, height, servers, worlds);
        MenuScene scene = stage.Open(screen);
        foreach (string step in steps)
        {
            stage.Send(scene, step);
        }

        _ = report.Append(name).Append(": ").AppendLine(stage.Picture(scene));
    }

    // The language is process-wide, so it is chosen here, in the class that holds the "GameText" collection.
    private static MenuRecordStage Stage(string language = "en", int width = 1280, int height = 720, int servers = 2, int worlds = 3)
    {
        _ = GameText.Initialize(language);
        return new MenuRecordStage(width, height, servers, worlds);
    }

    private static void Play(MenuRecordStage stage, string screen, string name, string[] steps)
    {
        MenuScene scene = stage.Open(screen);
        StringBuilder report = new();
        _ = report.Append("open: ").AppendLine(stage.State(scene));
        foreach (string step in steps)
        {
            stage.Send(scene, step);
            _ = report.Append(step).Append(": ").AppendLine(stage.State(scene));
        }

        // A new world's seed is drawn: nine digits, in the field and in what is made.
        Check(name, new StringBuilder(DrawnSeed().Replace(report.ToString(), "random")));
    }

    private static void Arrange(MenuRecordStage stage, Held held, string? refusal, CancellationToken gate)
    {
        List<string> calls = stage.Calls;
        stage.Session.Races.Returns(TestRaces.Synced());
        stage.Host.StartAsync(Arg.Any<LocalWorldEntry>(), Arg.Any<CancellationToken>()).Returns(call =>
        {
            calls.Add($"host start[{call.Arg<LocalWorldEntry>().Id}]");
            return Gated(held == Held.Host, new LocalWorldEndpoint("127.0.0.1", 59001, 59002, "local", "SECRET"), call.Arg<CancellationToken>(), gate);
        });
        stage.Session.LogoutAsync(Arg.Any<CancellationToken>()).Returns(_ =>
        {
            calls.Add("logout");
            return Task.CompletedTask;
        });
        stage.Host.StopAsync().Returns(_ =>
        {
            calls.Add("host stop");
            return Task.FromResult(default(LocalWorldStop)!);
        });
        stage.Session.LoginAsync(default!, default, default!, default!, default).ReturnsForAnyArgs(call =>
        {
            calls.Add($"login[{call.ArgAt<string>(0)}:{call.ArgAt<ushort>(1).ToString(CultureInfo.InvariantCulture)},{call.ArgAt<string>(2)},{call.ArgAt<string>(3)}]");
            return Gated(held == Held.Login, new AuthenticationOutcome(AuthenticationStatus.SignedIn), call.Arg<CancellationToken>(), gate);
        });
        Guid hero = new("11111111-1111-1111-1111-111111111111");
        stage.Session.ListCharactersAsync(Arg.Any<CancellationToken>()).Returns(call =>
        {
            calls.Add("characters");
            IReadOnlyList<CharacterRosterEntry> roster = [new(hero, "kestrel", 4, 1, 0f, 0f)];
            return Gated(held == Held.Hero, roster, call.Arg<CancellationToken>(), gate);
        });
        stage.Session.EnterWorldAsync(Arg.Any<Guid>(), Arg.Any<CharacterLook?>(), Arg.Any<CancellationToken>()).Returns(_ =>
        {
            calls.Add("enter");
            return Task.FromResult(refusal is null ? (true, "entered") : (false, refusal));
        });
    }

    private static async Task<T> Gated<T>(bool held, T value, CancellationToken ct, CancellationToken never)
    {
        if (held)
        {
            using CancellationTokenSource either = CancellationTokenSource.CreateLinkedTokenSource(ct, never);
            await Task.Delay(Timeout.Infinite, either.Token).ConfigureAwait(false);
        }

        return value;
    }

    private static void Check(string name, StringBuilder actual)
    {
        string text = actual.ToString().ReplaceLineEndings("\n");
        Section(name).Should().Be(text, name);
    }

    private static string Section(string name)
    {
        if (!File.Exists(s_expected))
        {
            return string.Empty;
        }

        string all = File.ReadAllText(s_expected).ReplaceLineEndings("\n");
        int start = all.IndexOf($"== {name}\n", StringComparison.Ordinal);
        if (start < 0)
        {
            return string.Empty;
        }

        start += name.Length + 4;
        int end = all.IndexOf("\n== ", start, StringComparison.Ordinal);
        return end < 0 ? all[start..] : all[start..(end + 1)];
    }

    [GeneratedRegex(@"(?<=[,'])\d{9}(?=[,'a-z])")]
    private static partial Regex DrawnSeed();

    private enum Held
    {
        None,
        Host,
        Login,
        Hero,
    }
}
