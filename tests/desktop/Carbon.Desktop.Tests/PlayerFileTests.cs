// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Carbon.Desktop.Abstractions.Configuration.Servers;
using Carbon.Desktop.Abstractions.Configuration.Settings;
using Carbon.Desktop.Abstractions.Identity;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Testing;
using FluentAssertions;
using Nalix.Abstractions.Primitives;
using Nalix.Environment.Random;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The player's own files (accounts, settings, servers): one bad line costs one line, and nothing is lost unseen.</summary>
public sealed class PlayerFileTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), $"carbon-player-files-{Guid.NewGuid():N}");
    private readonly StringWriter _reports = new();

    public PlayerFileTests() => _ = Directory.CreateDirectory(_dir);

    public void Dispose()
    {
        _reports.Dispose();
        Directory.Delete(_dir, recursive: true);
    }

    [Fact]
    public void Accounts_OneBadLineAndOneImpossibleDate_CostOnlyThose()
    {
        Bytes32 first = RandomToken();
        Bytes32 last = RandomToken();
        Bytes32 broken = RandomToken();
        string path = this.Write(
            "account.ini",
            Section("first", "one.example", first) +
            $"tokn {broken}\n" +
            Section("dated", "two.example", RandomToken(), "999999999999999") +
            Section("last", "three.example", last));
        byte[] old = File.ReadAllBytes(path);
        FileRememberedAccountStore store = new(path, _reports);

        store.Save(new RememberedAccount("new", "four.example", 57207, RandomToken(), ManualClock.DefaultStart.AddDays(1)));

        store.LoadForServer("one.example", 57207)!.Token.Should().Be(first);
        store.LoadForServer("three.example", 57207)!.Token.Should().Be(last);
        store.LoadForServer("four.example", 57207).Should().NotBeNull();
        store.LoadForServer("two.example", 57207).Should().BeNull();
        File.ReadAllBytes(path + ".bak").Should().Equal(old);
        _reports.ToString().Should().Contain("account.ini:7: line skipped").And.Contain("account.ini:9: entry skipped");
        _reports.ToString().Should().NotContain(broken.ToString()).And.NotContain(first.ToString());
    }

    [Fact]
    public void Accounts_AFileThatCannotBeOpened_IsNotWrittenOverAndSigningOutFails()
    {
        string path = this.Write("account.ini", Section("kept", "one.example", RandomToken()));
        byte[] old = File.ReadAllBytes(path);
        FileRememberedAccountStore store = new(path, _reports);
        using (Lock(path))
        {
            store.Load().Should().BeNull();
            FluentActions.Invoking(() => store.Save(new RememberedAccount("new", "two.example", 57207, RandomToken(), ManualClock.DefaultStart)))
                .Should().Throw<IOException>();
            FluentActions.Invoking(() => store.Clear("one.example", 57207)).Should().Throw<IOException>();
        }

        File.ReadAllBytes(path).Should().Equal(old);
    }

    [Fact]
    public void Accounts_SigningOut_LeavesTheTokenInNoFile()
    {
        Bytes32 gone = RandomToken();
        string path = this.Write("account.ini", Section("kept", "one.example", RandomToken()) + Section("gone", "two.example", gone) + "junk\n");
        File.Copy(path, path + ".bak");
        FileRememberedAccountStore store = new(path, _reports);

        store.Clear("two.example", 57207);

        foreach (string file in Directory.GetFiles(_dir))
        {
            File.ReadAllText(file).Should().NotContain(gone.ToString(), "{0} must not keep it", Path.GetFileName(file));
        }

        store.LoadForServer("one.example", 57207).Should().NotBeNull();
    }

    [Theory]
    [InlineData("the copy holds it and the file cannot name its server")]
    [InlineData("the entry is broken past reading")]
    [InlineData("a crash left a file beside it")]
    [InlineData("a crash left a file beside the copy")]
    public void Accounts_SigningOut_LeavesNoByteOfTheTokenInTheFolder(string state)
    {
        Bytes32 gone = RandomToken();
        string kept = Section("kept", "one.example", RandomToken());
        string both = kept + Section("gone", "two.example", gone);
        string path = this.Write("account.ini", kept);
        _ = state switch
        {
            "the copy holds it and the file cannot name its server" => this.Write("account.ini.bak", both),
            "the entry is broken past reading" => this.Write("account.ini.bak", both.Replace("[account.two", "account.two", StringComparison.Ordinal)),
            "a crash left a file beside it" => this.Write($"account.ini.{Guid.NewGuid():N}.tmp", both),
            _ => this.Write($"account.ini.bak.{Guid.NewGuid():N}.tmp", both),
        };
        FileRememberedAccountStore store = new(path, _reports);

        store.Clear("two.example", 57207);

        foreach (string file in Directory.GetFiles(_dir))
        {
            File.ReadAllText(file).Should().NotContain(gone.ToString(), "{0} must not keep it", Path.GetFileName(file));
        }

        store.LoadForServer("one.example", 57207).Should().NotBeNull();
    }

    [Fact]
    public void Accounts_SigningOutOfASectionThatCannotBeRead_StillRemovesItsToken()
    {
        Bytes32 gone = RandomToken();
        string path = this.Write("account.ini", Section("kept", "one.example", RandomToken()) + Section("gone", "two.example", gone).Replace("username", "usernam e", StringComparison.Ordinal));
        FileRememberedAccountStore store = new(path, _reports);

        store.Clear("two.example", 57207);

        File.ReadAllText(path).Should().NotContain(gone.ToString());
        File.Exists(path + ".bak").Should().BeFalse();
    }

    [Fact]
    public void Accounts_ForgettingAServerTheFileHoldsNothingOf_LeavesTheFileAlone()
    {
        string path = this.Write("account.ini", Section("kept", "one.example", RandomToken()) + "junk\n");
        byte[] old = File.ReadAllBytes(path);
        FileRememberedAccountStore store = new(path, _reports);

        store.Clear("two.example", 57207);

        File.ReadAllBytes(path).Should().Equal(old);
    }

    [Fact]
    public void Accounts_TheCopy_IsReadableByItsOwnerOnly()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        string path = this.Write("account.ini", Section("kept", "one.example", RandomToken()) + "junk\n");
        File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.GroupRead | UnixFileMode.OtherRead);
        FileRememberedAccountStore store = new(path, _reports);

        store.Save(new RememberedAccount("new", "two.example", 57207, RandomToken(), ManualClock.DefaultStart));

        File.GetUnixFileMode(path).Should().Be(UnixFileMode.UserRead | UnixFileMode.UserWrite);
        File.GetUnixFileMode(path + ".bak").Should().Be(UnixFileMode.UserRead | UnixFileMode.UserWrite);
    }

    [Fact]
    public void Settings_OneBadLine_KeepsEveryOtherSettingAndTheOldFile()
    {
        string path = this.Write("settings.ini", "general.language = vi\nbroken\ndisplay.camera_zoom = 0\naudio.music_volume = 7\n");
        byte[] old = File.ReadAllBytes(path);

        UiSettingsStore settings = new(path);
        settings.Settings.Audio.SfxVolume = 9;
        settings.SaveAll();

        UiSettings saved = SettingsFiles.Load(path);
        (saved.General.Language, saved.Display.CameraZoomPreset, saved.Audio.MusicVolume, saved.Audio.SfxVolume).Should().Be(("vi", 0, 7, 9));
        File.ReadAllBytes(path + ".bak").Should().Equal(old);
    }

    [Fact]
    public void Settings_AFileThatCannotBeOpened_IsNotWrittenOver()
    {
        string path = this.Write("settings.ini", "general.language = vi\n");
        byte[] old = File.ReadAllBytes(path);
        UiSettingsStore settings;
        using (Lock(path))
        {
            settings = new UiSettingsStore(path);
            settings.SaveAll();
            new WindowPreferenceFile(path).Save(new WindowPreferences(Width: 800));
        }

        File.ReadAllBytes(path).Should().Equal(old);

        settings.SaveAll();

        File.ReadAllBytes(path + ".bak").Should().Equal(old, "these settings never saw the file");
    }

    [Fact]
    public void Servers_OneBadLineAndOneBadPort_KeepTheOthersAndTheOldFile()
    {
        string path = this.Write(
            "user_servers.ini",
            "[server.a]\nname = A\nhost = a.example\nport = 1\nbroken\n[server.b]\nname = B\nhost = b.example\nport = x\n[server.c]\nname = C\nhost = c.example\nport = 3\n");
        byte[] old = File.ReadAllBytes(path);
        FileUserServerStore store = new(path, _reports);

        IReadOnlyList<GameServer> servers = store.Load();
        store.Save(servers);

        servers.Should().HaveCount(2);
        store.Load().Should().BeEquivalentTo(servers);
        store.LoadFailed.Should().BeFalse();
        File.ReadAllBytes(path + ".bak").Should().Equal(old);
        _reports.ToString().Should().Contain("user_servers.ini:5: line skipped").And.Contain("user_servers.ini:7: entry skipped");
    }

    private static FileStream Lock(string path) => new(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);

    private static Bytes32 RandomToken() => new(Csprng.GetBytes(Bytes32.Size));

    private static string Section(string user, string host, Bytes32 token, string expires = "1893456000") =>
        $"[account.{host.Replace('.', '_')}_57207]\nusername = {user}\nhost = {host}\nport = 57207\ntoken = {token}\nexpires = {expires}\n";

    private string Write(string name, string content)
    {
        string path = Path.Combine(_dir, name);
        File.WriteAllText(path, content, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        return path;
    }
}
