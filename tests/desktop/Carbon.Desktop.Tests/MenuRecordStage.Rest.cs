// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using Carbon.Configuration.Modding;
using Carbon.Configuration.Modding.Assets;
using Carbon.Contracts.Identity.Characters;
using Carbon.Desktop.Abstractions.Singleplayer.Storage;
using Carbon.Desktop.Hud.Settings.Mods;
using Carbon.Desktop.Scenes;
using Carbon.Desktop.Scenes.Frame;
using Carbon.Desktop.Scenes.Mods;
using Carbon.Desktop.Scenes.Profile;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Desktop.Ui.Menu.Widgets;
using Carbon.Progression.Races;
using NSubstitute;

namespace Carbon.Desktop.Tests;

/// <summary>What the stage knows about the screens of <see cref="MenuRestRecordTests"/>.</summary>
internal sealed partial class MenuRecordStage
{
    /// <summary>Opens a screen by name: <c>title</c>, <c>profile</c>, <c>mods</c>, <c>language</c>, <c>options</c>, <c>join</c> or
    /// <c>loading</c>.</summary>
    public MenuScene Screen(string screen) => this.Show(screen switch
    {
        "title" => Versioned(new StartScene(this.Flow)),
        "profile" => new ProfileScene(this.Flow, races: Races()),
        "mods" => new ModsScene(this.Flow),
        "language" => new LanguageScene(this.Flow),
        "options" => new MenuSettingsScene(this.Flow),
        "join" => new ServerJoinScene(this.Flow),
        "loading" => this.Starting(),
        _ => throw new ArgumentOutOfRangeException(nameof(screen), screen, null),
    });

    // The version line follows each release, so the record holds one that does not.
    private static StartScene Versioned(StartScene scene)
    {
        typeof(TitlePainter).GetField("_versionText", Hidden)!.SetValue(Read(scene, "_title"), "Carbon 1.2.3");
        return scene;
    }

    // A start that the host never answers, so the screen stays as it opened.
    private WorldLoadingScene Starting()
    {
        this.Host.StartAsync(default!, default).ReturnsForAnyArgs(new TaskCompletionSource<LocalWorldEndpoint>().Task);
        return new WorldLoadingScene(this.Flow, this.Worlds.List()[0]);
    }

    /// <summary>Gets the folder the stage keeps its packs in.</summary>
    public string ModsDirectory => Path.Combine(_dir, "mods");

    /// <summary>Writes <paramref name="count"/> packs into the mods folder, the first half enabled.</summary>
    public void Packs(int count)
    {
        for (int i = 0; i < count; i++)
        {
            this.Pack(string.Create(CultureInfo.InvariantCulture, $"pack_{i:00}"), i < (count + 1) / 2);
        }
    }

    public void Pack(string id, bool enabled)
    {
        string root = Path.Combine(_dir, "mods", id);
        _ = Directory.CreateDirectory(Path.Combine(root, "assets"));
        File.WriteAllText(
            Path.Combine(root, "mod.json"),
            $$"""{"id":"{{id}}","name":"Pack {{id}}","version":"1.0.0","description":"Recorded","enabled":{{(enabled ? "true" : "false")}}}""");
    }

    /// <summary>Writes a pack whose manifest cannot be read, which the screen leaves out and names.</summary>
    public void BrokenPack(string id)
    {
        string root = Path.Combine(_dir, "mods", id);
        _ = Directory.CreateDirectory(root);
        File.WriteAllText(Path.Combine(root, "mod.json"), "{");
    }

    /// <summary>A server with one pack, which the screen shows locked.</summary>
    public void ServerPack(string id)
    {
        this.Session.IsConnected.Returns(true);
        this.Session.ServerModAssets.Returns(new SyncedServerModAssets(1, [new ServerModSummary(id, "Realm Pack", "2.0.0")], null, [], [], [], []));
    }

    /// <summary>A download of server packs that is under way.</summary>
    public void Downloading() =>
        this.Session.ModAssetSyncProgress.Returns(new ModAssetSyncProgress(true, 3, 10, 1_048_576, 4_194_304));

    /// <summary>Gives every option of the hero on <paramref name="profile"/> a choice past all that a roll picks from.</summary>
    public static void DressAsNoRollDoes(MenuScene profile)
    {
        object appearance = Read(((ProfileScene)profile).Page, "_appearance")!;
        Array.Fill((byte[])Read(appearance, "_choices")!, byte.MaxValue);
    }

    /// <summary>Where the profile screen, the mods screen or another one stands, and what the last steps did.</summary>
    public string Standing(MenuScene scene)
    {
        StringBuilder state = new();
        switch (scene)
        {
            case ProfileScene profile:
                this.AppendProfile(state, profile);
                break;
            case ModsScene mods:
                this.AppendMods(state, mods);
                break;
            default:
                _ = state.Append(scene.GetType().Name);
                break;
        }

        _ = state.Append(" status='").Append(scene.Status.Message).Append("' sounds=").Append(this.TakeSounds())
            .Append(" scene=").Append(this.TakeChanged());
        return state.ToString();
    }

    public string TakeSounds()
    {
        string sounds = _sounds.Started.Count == 0
            ? "-"
            : string.Join(';', _sounds.Started.Select(file => file.TrimEnd('0', '1', '2', '3', '4', '5', '6', '7', '8', '9').TrimEnd('_')));
        _sounds.Started.Clear();
        return sounds;
    }

    // Two races, so the race row turns; the second has three bodies, drawn by a picker, and six options, which scroll.
    private static RaceCatalog Races()
    {
        JsonNode root = JsonNode.Parse(TestRaces.ShippedJson())!;
        JsonArray races = root["races"]!.AsArray();
        JsonNode tall = races[0]!.DeepClone();
        tall["id"] = 7;
        tall["code"] = "tall";
        JsonArray bodies = tall["bodies"]!.AsArray();
        JsonNode third = bodies[0]!.DeepClone();
        third["id"] = 2;
        third["code"] = "third";
        bodies.Add(third);
        JsonArray options = tall["options"]!.AsArray();
        for (int i = 0; i < 2; i++)
        {
            JsonNode more = options[i]!.DeepClone();
            more["code"] = string.Create(CultureInfo.InvariantCulture, $"more_{i}");
            more["role"] = string.Create(CultureInfo.InvariantCulture, $"more_{i}");
            options.Add(more);
        }

        races.Add(tall);
        return TestRaces.Synced(System.Text.Encoding.UTF8.GetBytes(root.ToJsonString())).Current!;
    }

    private void AppendProfile(StringBuilder state, ProfileScene profile)
    {
        CharacterLook look = profile.Page.Look;
        _ = state.Append(CultureInfo.InvariantCulture, $"name='{profile.Page.NameField.Text}' note={profile.Page.NameField.Feedback}:'{profile.Page.NameField.FeedbackMessage}'")
            .Append(CultureInfo.InvariantCulture, $" look={look.RaceId}/{look.BodyType}/");
        for (int i = 0; i < look.OptionCount; i++)
        {
            _ = state.Append(look.GetOption(i));
        }

        ProfileStop stop = (ProfileStop)Read(Read(Read(profile.Page, "_buttons")!, "_ring")!, "Current")!;
        string focus = profile.Page.NameField.IsFocused ? "name"
            : stop == ProfileStop.Name ? "-"
            : stop is >= ProfileStop.Race and <= ProfileStop.Option3 ? $"row{(stop - ProfileStop.Race).ToString(CultureInfo.InvariantCulture)}"
            : stop.ToString();
        _ = state.Append(CultureInfo.InvariantCulture, $" focus={focus} turn={profile.Page.TurnIndex} scroll={(int)Read(Read(profile.Page, "_rows")!, "<Scrolled>k__BackingField")!}")
            .Append(CultureInfo.InvariantCulture, $" saved='{this.Flow.Files.Heroes.Profile.Name}'/{this.Flow.Files.Heroes.Profile.Look.RaceId}/{this.Flow.Files.Heroes.Profile.Look.BodyType}/")
            .Append(string.Concat(Enumerable.Range(0, this.Flow.Files.Heroes.Profile.Look.OptionCount).Select(this.Flow.Files.Heroes.Profile.Look.GetOption)));
    }

    private void AppendMods(StringBuilder state, ModsScene mods)
    {
        MenuTextField search = (MenuTextField)Read(mods.Page, "_searchField")!;
        ModsStop button = (ModsStop)Read(Read(Read(mods.Page, "_controls")!, "_ring")!, "Current")!;
        string focus = search.IsFocused ? "search"
            : mods.Page.Board.Cursor.Column != ModPackColumn.None ? Cursor(mods)
            : button switch { ModsStop.OpenFolder => "open-folder", ModsStop.Refresh => "refresh", ModsStop.Done => "done", ModsStop.None or ModsStop.Search or ModsStop.Available or ModsStop.Chosen or _ => "-" };
        string toggles = Path.Combine(_dir, "mods", ModPackFormat.ToggleFileName);
        _ = state.Append("focus=").Append(focus)
            .Append(" search='").Append(search.Text).Append('\'')
            .Append(" available=[").Append(Ids(mods.Page.Board.Packs.Available)).Append(']')
            .Append(" chosen=[").Append(Ids(mods.Page.Board.Packs.Chosen)).Append(']')
            .Append(" file=").Append(File.Exists(toggles) ? string.Concat(File.ReadAllText(toggles).Where(c => !char.IsWhiteSpace(c))) : "-");
    }

    private static string Cursor(ModsScene mods)
    {
        foreach (ModPackRow row in mods.Page.Board.Packs.Available.Concat(mods.Page.Board.Packs.Chosen))
        {
            if (mods.Page.Board.Cursor.IsOn(row))
            {
                return $"{mods.Page.Board.Cursor.Column.ToString().ToLowerInvariant()}:{row.Id}";
            }
        }

        return mods.Page.Board.Cursor.Column.ToString().ToLowerInvariant();
    }

    private static string Ids(IReadOnlyList<ModPackRow> rows) =>
        string.Join(',', rows.Select(row => row.IsLocked ? row.Id + "!" : row.Id));
}
