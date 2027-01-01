// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.App.Abstractions.Localization;
using Carbon.App.Abstractions.Singleplayer;
using Carbon.App.Abstractions.Singleplayer.Storage;
using Carbon.App.Ui.Menu.Widgets;
using Carbon.App.Ui.Skin;
using Carbon.Desktop.Menu;
using Carbon.Desktop.Menu.Browsing;
using Carbon.Desktop.Menu.Browsing.Worlds;
using Carbon.Desktop.Scenes.Menus;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.Windowing.Input;

namespace Carbon.Desktop.Scenes.Browsing.Worlds;

/// <summary>The list page of the world screen: the search box, the world rows and the two footer rows of buttons.</summary>
internal sealed class WorldListPage : IMenuPage
{
    private const int VisibleRows = 5;
    private const float RowPitch = 84f;
    private const float RowHeight = 74f;
    private const float ListWidth = 720f;

    private readonly MenuFlow _flow;
    private readonly LocalWorldList _worlds;
    private readonly WorldDraft _draft;
    private readonly Action<MenuStatus> _status;
    private readonly MenuTextField _search = new(
        string.Empty,
        GameText.Get("singleplayer.search_hint"),
        string.Empty,
        isPassword: false,
        maxLength: 48)
    {
        Icon = MenuFieldIcon.Search,
    };
    private readonly MenuListView _view;
    private readonly WorldRows _rows;
    private readonly WorldFooter _footer;
    private readonly WorldListFocus _focus;
    private readonly WorldDeletion _deletion;
    private readonly LocalWorldBackup _backup = new();
    private readonly WorldFolder _folder;
    private Task<string>? _backupTask;

    public WorldListPage(MenuFlow flow, LocalWorldList worlds, WorldDraft draft, Action<MenuStatus> status)
        : this(flow, worlds, draft, status, new WorldFolder(flow.Stage.ShowFolder))
    {
    }

    internal WorldListPage(MenuFlow flow, LocalWorldList worlds, WorldDraft draft, Action<MenuStatus> status, WorldFolder folder)
    {
        _flow = flow;
        _worlds = worlds;
        _draft = draft;
        _status = status;
        _folder = folder;
        _view = new MenuListView(VisibleRows, RowHeight, RowPitch, flow.Stage.Audio);
        _rows = new WorldRows(worlds, _view, flow.Stage.Ui);
        _footer = new WorldFooter(
            flow.Stage.Audio,
            () => _worlds.Selected is not null,
            focused => _search.IsFocused = focused,
            () => _backupTask is not null,
            () => !_worlds.HasNone);
        _focus = new WorldListFocus(worlds, _view, _footer.Ring, _search);
        _deletion = new WorldDeletion(worlds, _view.Question, status);
    }

    public string Title => GameText.Get("singleplayer.header");

    public float BandTop => 104f;

    /// <inheritdoc/>
    public float BandInset => PagedMenuScene.PageBandInset;

    /// <summary>Gets the focused stop.</summary>
    internal WorldStop Focus => _footer.Ring.Current;

    /// <summary>Gets the listed worlds and the selected one.</summary>
    internal LocalWorldList Worlds => _worlds;

    internal MenuListView View => _view;

    internal MenuTextField SearchField => _search;

    /// <summary>Gets or sets the pictures of the worlds' lands that the rows show.</summary>
    internal LandThumbnailTextures? Lands
    {
        get => _rows.Lands;
        set => _rows.Lands = value;
    }

    internal WorldFooter Footer => _footer;

    /// <summary>Reads the worlds again, keeping the selection.</summary>
    public void Reload()
    {
        if (_worlds.Reload() is { } failure)
        {
            _status(failure);
        }
    }

    /// <summary>Takes the focus back after the form was cancelled.</summary>
    public void Return() => _focus.Return();

    /// <summary>Opens the world the form just made, leaving the list behind it unfiltered.</summary>
    public MenuStep OpenCreated(LocalWorldEntry world)
    {
        _search.Text = string.Empty;
        return this.Launch(world) with { Page = MenuPageChange.List };
    }

    public RectangleF Layout(int width, float bandTop, float bandBottom)
    {
        _focus.Sync();
        float searchW = 480f;
        _search.Bounds = new RectangleF(MathF.Floor((width - searchW) * 0.5f), 60f, searchW, 38f);

        float listX = MathF.Floor((width - ListWidth) * 0.5f);
        float startY = bandTop + 14f;
        _view.Layout(listX, startY, ListWidth);
        RectangleF emptyBox = new(listX, MathF.Floor((bandTop + bandBottom - WorldRows.EmptyHeight) * 0.5f), ListWidth, WorldRows.EmptyHeight);
        _rows.Layout(_worlds.HasNone ? emptyBox : new RectangleF(listX, startY, ListWidth, RowHeight));
        _footer.Layout(width, bandBottom, _worlds.HasNone ? WorldRows.CreateIn(in emptyBox) : null);
        return new RectangleF(listX, bandTop, ListWidth, _footer.Bottom - bandTop);
    }

    public MenuStep Update(in MenuFrame frame)
    {
        this.PollBackup();
        _focus.Sync();
        bool reducedMotion = _flow.Files.Settings.Settings.Display.ReduceMotion;
        if (_view.UpdateQuestion(in frame, _flow.Stage.Ui.CanvasWidth, _flow.Stage.Ui.CanvasHeight, reducedMotion, out MenuFormAction answer))
        {
            if (answer != MenuFormAction.None)
            {
                _focus.Return();
                _deletion.Answer(answer);
            }

            return default;
        }

        if (frame.Keys.IsKeyPressed(Key.Escape))
        {
            return MenuStep.To(this.Start);
        }

        bool tab = frame.Keys.IsKeyPressed(Key.Tab);
        _focus.FollowSearch(in frame);
        if (tab)
        {
            _focus.Tab(reverse: frame.Shift);
        }

        bool enter = frame.Enter && !tab;
        bool activate = frame.Activate && !tab;
        _search.Update(frame.Dt, frame.Pointer, leftPressed: false);
        _worlds.Filter(_search.Text);
        _focus.Sync();
        _view.Wheel(frame.Wheel);
        _focus.FollowArrows(in frame);

        if (_view.Click(in frame) is { } click)
        {
            // The play mark sits at the right end of the chosen row.
            bool clickedPlay = _worlds.SelectedIndex == click.Index && frame.Pointer.X >= click.Row.Right - 48f;
            _focus.Choose(click.Index);
            if (click.IsDouble || clickedPlay)
            {
                return this.Launch(_worlds.Items[click.Index]);
            }
        }

        return this.UpdateButtons(in frame, activate, enter);
    }

    public void AppendChar(char ch) => _ = _search.AppendChar(ch);

    public void Backspace() => _search.Backspace();

    public void DrawSkins(SpriteBatch spriteBatch, NineSliceUiSkin skin)
    {
        _search.DrawSkin(spriteBatch, skin);
        _rows.DrawSkins(spriteBatch, skin);
        _footer.Ring.DrawSkins(spriteBatch, skin);
    }

    public void DrawGeometry(GeometryBatch geometry, BitmapFont font, in MenuCanvas canvas)
    {
        _search.DrawCursorGeometry(geometry, font);
        _rows.DrawGeometry(geometry, font, _focus.IsOnList, canvas.Time);
        _footer.Ring.DrawOverlays(geometry);
    }

    public void DrawTexts(SpriteBatch spriteBatch, BitmapFont font, in MenuCanvas canvas)
    {
        _search.DrawText(spriteBatch, font);
        _rows.DrawTexts(spriteBatch, font);
        _footer.Ring.DrawTexts(spriteBatch, font);
        _view.DrawQuestion(spriteBatch, font, in canvas);
    }

    private MenuStep UpdateButtons(in MenuFrame frame, bool activate, bool enter)
    {
        LocalWorldEntry? selected = _worlds.Selected;
        bool hasSelection = selected is not null;
        MenuButtonRing<WorldStop> ring = _footer.Ring;
        _footer.Allow(hasSelection, _backupTask is not null);
        ring.Show();
        WorldStop? pressed = ring.Update(in frame, activate);
        switch (pressed)
        {
            case WorldStop.Back:
                return MenuStep.To(this.Start);
            case WorldStop.Create:
                _draft.OpenCreate();
                return this.OpenForm();
            case WorldStop.Edit:
                _draft.OpenEdit(selected!);
                return this.OpenForm();
            case WorldStop.Recreate:
                _draft.OpenRecreate(selected!);
                return this.OpenForm();
            case WorldStop.Backup:
                if (_backupTask is null && selected is not null)
                {
                    LocalWorldEntry target = selected;
                    _backupTask = Task.Run(() => _backup.Write(target, automatic: false));
                }

                return default;
            case WorldStop.OpenFolder:
                _status(_folder.Open(selected!));
                return default;
            case WorldStop.Delete:
                _search.IsFocused = false;
                _deletion.Ask(selected!.Name);
                return default;
            case WorldStop.Play:
                return this.Launch(selected!);
            case WorldStop.Search:
            case WorldStop.List:
            case null:
            default:
                break;
        }

        return enter && _focus.IsOnList ? this.Enter(selected) : default;
    }

    private void PollBackup()
    {
        if (_backupTask is not { IsCompleted: true } task)
        {
            return;
        }

        _backupTask = null;
        try
        {
            string path = task.GetAwaiter().GetResult();
            _status(new MenuStatus(GameText.Format("singleplayer.status.backup_saved", new TextArg("path", path)), IsError: false));
        }
        catch (LocalWorldInUseException)
        {
            _status(MenuStatus.Failed("singleplayer.error.world_open"));
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            Console.Error.WriteLine($"[Worlds] Could not back up the world: {ex.Message}");
            _status(MenuStatus.Failed("singleplayer.status.backup_failed"));
        }
    }

    // Enter on the empty list makes a world.
    private MenuStep Enter(LocalWorldEntry? selected)
    {
        if (selected is not null)
        {
            return this.Launch(selected);
        }

        _draft.OpenCreate();
        return this.OpenForm();
    }

    private MenuStep OpenForm()
    {
        _status(MenuStatus.None);
        return MenuStep.Form;
    }

    private StartScene Start() => new(_flow);

    private MenuStep Launch(LocalWorldEntry world) => MenuStep.To(() => new WorldLoadingScene(_flow, world));
}
