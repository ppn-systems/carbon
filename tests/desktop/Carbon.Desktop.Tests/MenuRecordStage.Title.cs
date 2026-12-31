// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Singleplayer;
using Carbon.Desktop.Abstractions.Singleplayer.Storage;
using Carbon.Desktop.Scenes;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Desktop.Ui.Menu;
using Carbon.Graphics.Batching.Common;
using NSubstitute;

namespace Carbon.Desktop.Tests;

/// <summary>What the stage knows about the title and the language screens of <see cref="TitleLanguageRecordTests"/>.</summary>
internal sealed partial class MenuRecordStage
{
    private TaskCompletionSource? _signIn;

    /// <summary>The title, after a local world that was not saved when <paramref name="unsaved"/> is set.</summary>
    public MenuScene Title(bool unsaved = false)
    {
        if (unsaved)
        {
            this.Host.IsRunning.Returns(true);
            this.Host.StopAsync().Returns(Task.FromResult(new LocalWorldStop(LocalWorldSave.NotSaved, null)));
            this.Flow.Entrance.ReturnToTitleAsync().GetAwaiter().GetResult();
        }

        // The profile page opens from here and reads them.
        this.Session.Races.Returns(TestRaces.Synced(TestRaces.ShippedJson()));
        return this.Screen("title");
    }

    /// <summary>The title of a client that signs in by itself; the sign-in ends with <see cref="SignInEnds"/>.</summary>
    public MenuScene SigningIn()
    {
        _signIn = new TaskCompletionSource();
        this.Session.InitializeAsync(default).ReturnsForAnyArgs(_signIn.Task);
        return this.Screen("title");
    }

    public void SignInEnds(MenuScene scene, bool succeeds)
    {
        if (succeeds)
        {
            _signIn!.SetResult();
        }
        else
        {
            _signIn!.SetException(new InvalidOperationException("refused"));
        }

        this.Frame(scene);
    }

    /// <summary>The language screen; with <paramref name="firstStart"/> no language is saved yet.</summary>
    public MenuScene Language(bool firstStart = false)
    {
        if (!firstStart)
        {
            return this.Screen("language");
        }

        this.Flow.Files.Settings.Settings.General.Language = string.Empty;
        return this.Show(new LanguageScene(this.Flow, isFirstStart: true));
    }

    /// <summary>Where a button of the title sits, as the point of a click.</summary>
    public static string Click(MenuScene title, StartMenuAction action)
    {
        RectangleF bounds = ((StartScene)title).ButtonBounds(action);
        return string.Create(CultureInfo.InvariantCulture, $"click:{bounds.X + (bounds.Width / 2f):0},{bounds.Y + (bounds.Height / 2f):0}");
    }

    /// <summary>Where the title or the language screen stands, and what the last steps did.</summary>
    public string Place(MenuScene scene)
    {
        StringBuilder state = new();
        if (scene is StartScene title)
        {
            _ = state.Append("focus=").Append(title.Focus)
                .Append(" notice=").Append(title.UnsavedNotice is null ? "-" : "open")
                .Append(" closed=").Append(_context.Window.ReceivedCalls().Count(call => call.GetMethodInfo().Name == "Close"));
        }
        else
        {
            LanguageScene language = (LanguageScene)scene;
            _ = state.Append("focus=").Append(LanguageFocus(language))
                .Append(" search='").Append(language.Page.SearchField.Text).Append('\'')
                .Append(" listed=[").Append(string.Join(',', language.Page.Selection.Listed.Select(locale => locale.Code))).Append(']')
                .Append(" shown=").Append(GameText.Current.Language)
                .Append(" saved='").Append(this.Flow.Files.Settings.Settings.General.Language).Append('\'');
        }

        _ = state.Append(" status='").Append(scene.Status.Message).Append("' sounds=").Append(this.TakeSounds())
            .Append(" scene=").Append(this.TakeChanged());
        return state.ToString();
    }

    private static string LanguageFocus(LanguageScene scene)
    {
        string stop = Read(scene.Page, "_focus")!.ToString()!;
        if (stop != "List")
        {
            return stop.ToLowerInvariant();
        }

        int marked = scene.Page.Selection.Marked;
        IReadOnlyList<LocaleInfo> listed = scene.Page.Selection.Listed;
        return marked >= 0 && marked < listed.Count ? $"list:{listed[marked].Code}" : "list";
    }
}
