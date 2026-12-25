// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Loader;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Identity;
using Carbon.Desktop.Hud.Minimap;
using Carbon.Testing;
using FluentAssertions;
using Nalix.Abstractions.Primitives;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>
/// The one folder of the player's files. The client is loaded a second time, so that it asks for its folder as a
/// client does that has just started.
/// </summary>
[Collection(nameof(ProcessFolderGroup))]
public sealed class PlayerDataFolderTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), $"carbon-data-folder-{Guid.NewGuid():N}");
    private readonly string _workingFolder = Environment.CurrentDirectory;
    private readonly string? _dataHome = Environment.GetEnvironmentVariable("XDG_DATA_HOME");

    private string StartedFrom => Path.Combine(_dir, "started-from");

    private string DataHome => Path.Combine(_dir, "data");

    public PlayerDataFolderTests()
    {
        _ = Directory.CreateDirectory(this.StartedFrom);
        Environment.SetEnvironmentVariable("XDG_DATA_HOME", this.DataHome);
        Environment.CurrentDirectory = this.StartedFrom;
    }

    public void Dispose()
    {
        Environment.CurrentDirectory = _workingFolder;
        Environment.SetEnvironmentVariable("XDG_DATA_HOME", _dataHome);
        Directory.Delete(_dir, recursive: true);
    }

    [Fact]
    public void Client_WithADataFolderThatDoesNotExist_WritesNothingIntoItsWorkingFolder()
    {
        // Windows and macOS do not take the folder from a variable a test can set.
        if (!OperatingSystem.IsLinux())
        {
            return;
        }

        ClientLoadContext client = new();
        try
        {
            Assembly abstractions = client.LoadFromAssemblyName(typeof(DesktopOptions).Assembly.GetName());
            Type optionsType = abstractions.GetType(typeof(DesktopOptions).FullName!, throwOnError: true)!;
            object options = optionsType.GetMethod(nameof(DesktopOptions.FromEnvironment))!.Invoke(null, [null])!;
            string Value(string property) => (string)optionsType.GetProperty(property)!.GetValue(options)!;

            string[] paths =
            [
                Value(nameof(DesktopOptions.AccountFile)),
                Value(nameof(DesktopOptions.ConfigCacheDirectory)),
                Value(nameof(DesktopOptions.ServerAssetCacheDirectory)),
                Value(nameof(DesktopOptions.WorldsDirectory)),
                Value(nameof(DesktopOptions.UserServersFile)),
            ];

            new FileRememberedAccountStore(paths[0]).Save(
                new RememberedAccount("kestrel", "one.example", 57207, new Bytes32([.. Enumerable.Repeat((byte)7, 32)]), ManualClock.DefaultStart));
            Type settingsType = abstractions.GetType(typeof(UiSettings).FullName!, throwOnError: true)!;
            object settings = Activator.CreateInstance(settingsType)!;
            Type store = abstractions.GetType("Carbon.Desktop.Abstractions.Configuration.UiSettingsStore", throwOnError: true)!;
            _ = store.GetMethod("Save")!.Invoke(null, [settings, null]);

            Assembly hud = client.LoadFromAssemblyName(typeof(ExploredMapArchive).Assembly.GetName());
            Type archiveType = hud.GetType(typeof(ExploredMapArchive).FullName!, throwOnError: true)!;
            object archive = Activator.CreateInstance(archiveType, [null])!;
            string maps = (string)archiveType.GetField("_directory", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(archive)!;

            string root = Path.Combine(this.DataHome, "Carbon");
            Directory.EnumerateFileSystemEntries(this.StartedFrom).Should().BeEmpty();
            paths.Append(maps).Should().Equal(
                Path.Combine(root, "account.ini"),
                Path.Combine(root, "config-cache"),
                Path.Combine(root, "cache", "server-packs"),
                Path.Combine(root, "worlds"),
                Path.Combine(root, "user_servers.ini"),
                Path.Combine(root, "maps"));
            File.Exists(Path.Combine(root, "account.ini")).Should().BeTrue();
            File.Exists(Path.Combine(root, "settings.ini")).Should().BeTrue();
        }
        finally
        {
            client.Unload();
        }
    }

    // The client's own assemblies are new, statics and all; everything they use is the test run's.
    private sealed class ClientLoadContext() : AssemblyLoadContext(isCollectible: true)
    {
        protected override Assembly? Load(AssemblyName assemblyName) =>
            assemblyName.Name is "Carbon.Desktop.Abstractions" or "Carbon.Desktop.Hud"
                ? this.LoadFromAssemblyPath(Path.Combine(AppContext.BaseDirectory, assemblyName.Name + ".dll"))
                : null;
    }
}
