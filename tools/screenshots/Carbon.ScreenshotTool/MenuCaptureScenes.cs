// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Threading.Tasks;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Menu;
using Carbon.Desktop.Networking.Identity;
using Carbon.Desktop.Scenes;
using Carbon.Desktop.Ui.Menu.Forms;
using Carbon.Graphics.Scenes.Abstractions;
using Carbon.Graphics.Scenes.Base;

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
            "profile" => () => new ProfileScene(flow, settings: ProfileFor(flow)),
            "singleplayer" => () => new SingleplayerWorldScene(flow),
            "server" => () => new ServerSelectScene(flow),
            Login => () => JoinWithAccount(flow),
            Register => () => new ServerJoinScene(flow),
            _ => null,
        };
    }

    // CARBON_CHARACTER_BODY picks the body the profile screen shows (ADR-042).
    private static UiSettings ProfileFor(MenuFlow flow)
    {
        UiSettings settings = flow.LoadProfileSettings();
        if (flow.Options.CharacterBodyCode is { } body && flow.Session.Races.Current is { } races)
        {
            settings.SetCharacterLook(SignInSession.StarterLook(races, body));
        }

        return settings;
    }

    private static ServerJoinScene JoinWithAccount(MenuFlow flow)
    {
        CreateAccount(flow).GetAwaiter().GetResult();
        return new ServerJoinScene(flow);
    }

    // The login screen needs an account under the profile name, and no session or remembered token. The window thread
    // waits here: this is screenshot tooling against its own throwaway server.
    private static async Task CreateAccount(MenuFlow flow)
    {
        _ = await flow.Session.RegisterAsync(flow.SelectedServer.Host, flow.SelectedServer.Port, flow.LoadProfileSettings().CharacterName, flow.Options.Password).ConfigureAwait(false);
        await flow.Session.LogoutAsync().ConfigureAwait(false);
    }
}
