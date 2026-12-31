// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Threading.Tasks;
using Carbon.Desktop.Abstractions.Configuration.Profiles;
using Carbon.Desktop.Abstractions.Singleplayer;
using Carbon.Desktop.Menu;
using Carbon.Desktop.Menu.Browsing.Worlds;
using Carbon.Desktop.Networking.Identity;
using Carbon.Desktop.Scenes;
using Carbon.Desktop.Scenes.Browsing;
using Carbon.Desktop.Ui.Menu.Forms;
using Carbon.Economy.Rules;
using Carbon.Graphics.Scenes.Abstractions;
using Carbon.Graphics.Scenes.Base;
using Carbon.Progression.Races;

namespace Carbon.ScreenshotTool;

/// <summary>
/// The menu screens <c>CARBON_CAPTURE_SCENE</c> can name (ADR-074, ADR-075): how each is opened from the start screen,
/// and when it shows what it names.
/// </summary>
internal static class MenuCaptureScenes
{
    private const string Login = "login";
    private const string Register = "register";
    private const string JoinScene = "server_join";

    // The capture value and the name the menu scene it shows answers to.
    private static readonly FrozenDictionary<string, string> s_sceneNames = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["start"] = "start",
        ["language"] = "language",
        ["options"] = "options",
        ["profile"] = "profile",
        ["singleplayer"] = "singleplayer",
        ["server"] = "server",
        ["lan_none"] = "server",
        ["lan_one"] = "server",
        ["lan_several"] = "server",
        ["world_list"] = "singleplayer",
        ["world_form"] = "singleplayer",
        ["world_rules"] = "singleplayer",
        ["world_once"] = "singleplayer",
        ["rules_once"] = "singleplayer",
        ["world_ended"] = "singleplayer",
        ["world_new"] = "singleplayer",
        ["world_blank"] = "singleplayer",
        ["world_again"] = "singleplayer",
        ["world_edit"] = "singleplayer",
        ["language_list"] = "language",
        ["mods_list"] = "mods",
        [Login] = JoinScene,
        [Register] = JoinScene,
    }.ToFrozenDictionary(StringComparer.Ordinal);

    /// <summary>Gets whether <paramref name="scene"/> is a screen the tool can capture.</summary>
    public static bool Knows(string scene) => s_sceneNames.ContainsKey(scene);

    /// <summary>Returns the menu scene name that shows <paramref name="scene"/>, or an empty string.</summary>
    public static string SceneNameFor(string scene) => s_sceneNames.GetValueOrDefault(scene, string.Empty);

    /// <summary>
    /// Gets whether <paramref name="current"/> shows <paramref name="scene"/>: the join gate is the login or the
    /// register screen only once the server has answered.
    /// </summary>
    public static bool Shows(string scene, IScene? current) => scene switch
    {
        Login => current is ServerJoinScene { Mode: ServerJoinMode.Login },
        Register => current is ServerJoinScene { Mode: ServerJoinMode.Register },
        _ => true,
    };

    /// <summary>
    /// Returns the factory of the screen to switch to from the start screen, or <see langword="null"/> to stay on it.
    /// </summary>
    public static Func<GameScene>? Open(string scene, MenuFlow flow)
    {
        ArgumentNullException.ThrowIfNull(flow);
        return scene switch
        {
            "language" => () => new LanguageScene(flow),
            "options" => () => new MenuSettingsScene(flow),
            "profile" => () => Profile(flow),
            "singleplayer" => () => new SingleplayerWorldScene(flow),
            "server" => () => new ServerSelectScene(flow),
            "lan_none" => () => Nearby(flow, CaptureNearbyWorlds.None()),
            "lan_one" => () => Nearby(flow, CaptureNearbyWorlds.One()),
            "lan_several" => () => Nearby(flow, CaptureNearbyWorlds.Several()),
            "world_list" => () => Worlds(flow),
            "world_form" => () => RuledForm(flow, CaptureListSamples.Harsh, showsRules: false),
            "world_rules" => () => RuledForm(flow, CaptureListSamples.Harsh, showsRules: true),
            "world_once" => () => RuledForm(flow, CaptureListSamples.OneLife, showsRules: false),
            "rules_once" => () => RuledForm(flow, CaptureListSamples.OneLife, showsRules: true),
            "world_ended" => () => Ended(flow),
            "world_new" => () => Form(flow, static (_, draft) => draft.OpenCreate(), "1337"),
            "world_blank" => () => Form(flow, static (_, draft) => draft.OpenCreate(), string.Empty),
            "world_again" => () => Form(flow, static (world, draft) => draft.OpenRecreate(world), seed: null),
            "world_edit" => () => Form(flow, static (world, draft) => draft.OpenEdit(world), seed: null),
            "language_list" => () => Languages(flow),
            "mods_list" => () => Mods(flow),
            Login => () => JoinWithAccount(flow),
            Register => () => Join(flow),
            _ => null,
        };
    }

    private static ServerSelectScene Nearby(MenuFlow flow, CaptureNearbyWorlds heard)
    {
        flow.Servers.Nearby?.Dispose();
        flow.Servers.Nearby = heard;
        return new ServerSelectScene(flow);
    }

    private static SingleplayerWorldScene Worlds(MenuFlow flow)
    {
        CaptureListSamples.Worlds(flow);
        return new SingleplayerWorldScene(flow);
    }

    private static SingleplayerWorldScene Ended(MenuFlow flow)
    {
        CaptureListSamples.EndedWorld(flow);
        return new SingleplayerWorldScene(flow);
    }

    // The form of a new world with rules that differ, or the page of those rules.
    private static SingleplayerWorldScene RuledForm(MenuFlow flow, WorldRules rules, bool showsRules)
    {
        SingleplayerWorldScene scene = Form(
            flow,
            (_, draft) =>
            {
                draft.OpenCreate();
                draft.Rules = rules;
            },
            "1337");
        if (showsRules)
        {
            scene.Take(context: null, MenuStep.Detail);
        }

        return scene;
    }

    // The form of the first sample world's screen. A new world's seed is drawn by chance, so the capture types its own.
    private static SingleplayerWorldScene Form(MenuFlow flow, Action<LocalWorldEntry, WorldDraft> open, string? seed)
    {
        CaptureListSamples.Worlds(flow);
        SingleplayerWorldScene scene = new(flow);
        open(flow.Worlds.Store.List()[0], scene.Form.Draft);
        scene.Take(context: null, MenuStep.Form);
        if (seed is not null)
        {
            scene.Form.Controls.Seed.Text = seed;
        }

        return scene;
    }

    private static LanguageScene Languages(MenuFlow flow)
    {
        CaptureListSamples.Languages();
        return new LanguageScene(flow);
    }

    // The scenario names its own mods folder (CARBON_MODS_DIR).
    private static ModsScene Mods(MenuFlow flow)
    {
        CaptureListSamples.Packs(flow.Options.Paths.ModsDirectory ?? throw new InvalidOperationException("mods_list needs CARBON_MODS_DIR"));
        return new ModsScene(flow);
    }

    // CARBON_CHARACTER_BODY picks the body the profile screen shows (ADR-042).
    private static ProfileScene Profile(MenuFlow flow)
    {
        if (flow.Options.Server.CharacterBodyCode is { } body)
        {
            // No server has sent its catalog yet, so the profile screen reads the shipped one.
            RaceCatalog races = flow.Session.Races.Current ?? RaceCatalog.LoadShippedDefaults();
            flow.Files.Heroes.Profile.Look = CharacterRoster.StarterLook(races, body);
        }

        return new ProfileScene(flow);
    }

    private static ServerJoinScene Join(MenuFlow flow)
    {
        ChooseName(flow);
        return new ServerJoinScene(flow);
    }

    private static ServerJoinScene JoinWithAccount(MenuFlow flow)
    {
        ChooseName(flow);
        CreateAccount(flow).GetAwaiter().GetResult();
        return new ServerJoinScene(flow);
    }

    // The join gate asks a player who still has the default name to choose one first. The hero's file is the
    // scenario's own (capture.sh gives each its XDG_DATA_HOME), and a chosen name is never replaced.
    private static void ChooseName(MenuFlow flow)
    {
        HeroStore heroes = flow.Files.Heroes;
        if (string.Equals(heroes.Profile.Name, HeroProfile.DefaultName, StringComparison.OrdinalIgnoreCase))
        {
            heroes.Profile.Name = flow.Options.Server.CharacterName;
            _ = heroes.Save(heroes.Profile);
        }
    }

    // The login screen needs an account under the profile name, and no session or remembered token. The window thread
    // waits here: this is screenshot tooling against its own throwaway server.
    private static async Task CreateAccount(MenuFlow flow)
    {
        _ = await flow.Session.RegisterAsync(flow.Entrance.Target.SelectedServer.Host, flow.Entrance.Target.SelectedServer.Port, flow.Files.Heroes.Profile.Name, flow.Options.Server.Password).ConfigureAwait(false);
        await flow.Session.LogoutAsync().ConfigureAwait(false);
    }
}
