// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.Configuration.Servers;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Menu;
using Carbon.Desktop.Menu.Browsing;
using Carbon.Desktop.Menu.Browsing.Servers;
using Carbon.Desktop.Menu.Joining;
using Carbon.Desktop.Scenes.Menus;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.Windowing.Input;

namespace Carbon.Desktop.Scenes.Browsing.Servers;

/// <summary>The list page of the server screen: the server rows and the two footer rows of buttons under them.</summary>
internal sealed class ServerListPage : IMenuPage
{
    private const int VisibleRows = 5;
    private const int MostRows = 7;
    private const float RowHeight = 60f;
    private const float RowPitch = 68f;
    private const float ListWidth = 680f;

    private readonly MenuFlow _flow;
    private readonly ServerBrowser _browser;
    private readonly ServerEntry _entry;
    private readonly Action<MenuStatus> _status;
    private readonly ServerRowPainter _painter = new(MostRows);
    private readonly NearbyRowPainter _nearby = new(MostRows);
    private readonly ServerFooter _footer;
    private readonly MenuListView _view;
    private readonly ServerListFocus _focus;

    private GameServer? _deleting;
    private Func<int, bool>? _hasFace;

    public ServerListPage(MenuFlow flow, ServerBrowser browser, ServerEntry entry, Action<MenuStatus> status)
    {
        _flow = flow;
        _browser = browser;
        _entry = entry;
        _status = status;
        _view = new MenuListView(VisibleRows, RowHeight, RowPitch, flow.Stage.Audio);
        _footer = new ServerFooter(
            flow.Stage.Audio, () => ServerBrowser.MayChange(_browser.Selected), () => _browser.MayJoin(_browser.Selected));
        _focus = new ServerListFocus(browser, _view, _footer.Ring);
        _focus.Sync();
    }

    public string Title => GameText.Get("login.header.server");

    public float BandTop => 76f;

    /// <inheritdoc/>
    public float BandInset => PagedMenuScene.PageBandInset;

    /// <summary>Gets the focused stop.</summary>
    internal ServerStop Focus => _footer.Ring.Current;

    /// <summary>Gets the row the focus is on while it is on the list.</summary>
    internal int FocusedRow => _focus.Row;

    internal MenuListView View => _view;

    internal ServerFooter Footer => _footer;

    public RectangleF Layout(int width, float bandTop, float bandBottom)
    {
        _focus.Sync();
        float listX = MathF.Floor((width - ListWidth) * 0.5f);
        // The foot of the band stays free for the status line.
        _view.Fit(bandBottom - bandTop - 58f, _browser.Rows.HasGroup ? MostRows : VisibleRows);
        _view.Layout(listX, bandTop + 18f, ListWidth);
        _footer.Layout(width, bandBottom);
        return new RectangleF(listX, bandTop, ListWidth, _footer.Bottom - bandTop);
    }

    public MenuStep Update(in MenuFrame frame)
    {
        MenuButtonRing<ServerStop> ring = _footer.Ring;
        if (_view.UpdateQuestion(in frame, _flow.Stage.Ui.CanvasWidth, _flow.Stage.Ui.CanvasHeight, this.ReducedMotion, out MenuFormAction answer))
        {
            this.Answer(answer);
            return default;
        }

        if (frame.Keys.IsKeyPressed(Key.Escape) || ring.Click(ServerStop.Back, in frame))
        {
            return MenuStep.To(this.Start);
        }

        _view.Wheel(frame.Wheel);
        if (frame.Keys.IsKeyPressed(Key.Tab))
        {
            _focus.Tab(reverse: frame.Shift);
        }
        else if (frame.Keys.IsKeyPressed(Key.Down))
        {
            _focus.Step(+1);
        }
        else if (frame.Keys.IsKeyPressed(Key.Up))
        {
            _focus.Step(-1);
        }

        if (_view.Click(in frame) is { } click && _browser.Rows.All[click.Index].Server is { } clicked)
        {
            _focus.Put(click.Index);
            _browser.Select(clicked);
            if (click.IsDouble)
            {
                return this.TryJoin(clicked);
            }
        }

        GameServer active = _browser.Active(_focus.IsOnList ? _focus.Row : -1);
        _footer.Allow(ServerBrowser.MayChange(active), _browser.MayJoin(active));
        ring.Show();
        bool activate = frame.Activate;
        ServerStop? pressed = ring.Update(in frame, activate);
        if (pressed is { } button)
        {
            return this.Press(button, active);
        }

        if (activate && _focus.IsOnList && _browser.Rows.All[_focus.Row].Server is { } focused)
        {
            _browser.Select(focused);
            return this.TryJoin(focused);
        }

        return default;
    }

    /// <summary>Deletes <paramref name="server"/> and says what happened.</summary>
    internal void Delete(GameServer server)
    {
        if (_browser.Delete(server) is { } status)
        {
            // The probes started anew, one for each server left: no row of the old list may ask for its own.
            _focus.Sync();
            _status(status);
        }
    }

    public void AppendChar(char ch)
    {
    }

    public void Backspace()
    {
    }

    public void DrawSkins(SpriteBatch spriteBatch, NineSliceUiSkin skin)
    {
        ServerRows rows = _browser.Rows;
        _view.DrawSkins(spriteBatch, skin, rows.IndexOf(_browser.Selected), _hasFace ??= this.HasFace);
        _footer.Ring.DrawSkins(spriteBatch, skin);
    }

    public void DrawGeometry(GeometryBatch geometry, BitmapFont font, in MenuCanvas canvas)
    {
        ServerRows rows = _browser.Rows;
        int chosen = rows.IndexOf(_browser.Selected);
        for (int i = _view.First; i < _view.End; i++)
        {
            RectangleF row = _view.Row(i);
            switch (rows.All[i].Kind)
            {
                case ServerRowKind.Server:
                    ServerRowPainter.DrawGeometry(geometry, in row, _browser.StatusOf(i), i == chosen);
                    break;
                case ServerRowKind.NearbyWorld:
                    NearbyRowPainter.DrawWorld(geometry, in row, rows.All[i], i == chosen);
                    break;
                case ServerRowKind.NearbyHeading:
                    NearbyRowPainter.DrawHeading(geometry, in row);
                    break;
                case ServerRowKind.NearbyNone:
                default:
                    NearbyRowPainter.DrawNone(geometry, in row);
                    break;
            }

            _view.DrawFocus(geometry, i, _focus.IsOnList && i == _focus.Row, canvas.Time);
        }

        _footer.Ring.DrawOverlays(geometry);
    }

    public void DrawTexts(SpriteBatch spriteBatch, BitmapFont font, in MenuCanvas canvas)
    {
        ServerRows rows = _browser.Rows;
        int chosen = rows.IndexOf(_browser.Selected);
        for (int i = _view.First; i < _view.End; i++)
        {
            RectangleF row = _view.Row(i);
            ServerRow shown = rows.All[i];
            if (shown.Kind == ServerRowKind.Server)
            {
                _painter.DrawTexts(spriteBatch, font, i - _view.First, shown.Server!, _browser.StatusOf(i), in row, i == chosen);
            }
            else
            {
                _nearby.DrawTexts(spriteBatch, font, i - _view.First, shown, rows.IsDeaf, in row, i == chosen);
            }
        }

        _footer.Ring.DrawTexts(spriteBatch, font);
        _view.DrawQuestion(spriteBatch, font, in canvas);
    }

    private bool ReducedMotion => _flow.Files.Settings.Settings.Display.ReduceMotion;

    private MenuStep Press(ServerStop button, GameServer active)
    {
        switch (button)
        {
            case ServerStop.Join:
                _browser.Select(active);
                return this.TryJoin(active);
            case ServerStop.Direct:
                _entry.OpenDirect(_browser.Selected);
                return this.OpenForm();
            case ServerStop.Add:
                _entry.OpenAdd();
                return this.OpenForm();
            case ServerStop.Edit:
                _entry.OpenEdit(active);
                return this.OpenForm();
            case ServerStop.Delete:
                this.Ask(active);
                return default;
            case ServerStop.Refresh:
                _browser.Check();
                return default;
            case ServerStop.Back:
                return MenuStep.To(this.Start);
            case ServerStop.List:
            default:
                return default;
        }
    }

    private MenuStep TryJoin(GameServer server)
    {
        if (_browser.MayJoin(server))
        {
            return MenuStep.To(this.Join);
        }

        _status(MenuStatus.Failed("multiplayer.lan_other_version"));
        return default;
    }

    private bool HasFace(int index) => _browser.Rows.All[index].Kind is ServerRowKind.Server or ServerRowKind.NearbyWorld;

    private MenuStep OpenForm()
    {
        _status(MenuStatus.None);
        return MenuStep.Form;
    }

    private void Ask(GameServer server)
    {
        _deleting = server;
        _status(MenuStatus.None);
        _view.Question.Open(
            GameText.Get("multiplayer.delete"),
            GameText.Format("multiplayer.status.confirm_delete", new TextArg("name", ServerNameWording.Of(server))),
            GameText.Get("multiplayer.confirm_delete"),
            GameText.Get("singleplayer.cancel"));
    }

    private void Answer(MenuFormAction answer)
    {
        if (answer == MenuFormAction.None || _deleting is not { } server)
        {
            return;
        }

        _deleting = null;
        if (answer == MenuFormAction.Submit)
        {
            this.Delete(server);
            return;
        }

        _focus.Put(Math.Max(0, _browser.IndexOf(server)));
    }

    private StartScene Start() => new(_flow);

    private ServerJoinScene Join() => new(_flow);
}
