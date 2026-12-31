// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Menu;
using Carbon.Desktop.Menu.Browsing;
using Carbon.Desktop.Menu.Browsing.Servers;
using Carbon.Desktop.Scenes.Browsing;
using Carbon.Desktop.Scenes.Browsing.Servers;
using Carbon.Graphics.Scenes.Abstractions;

namespace Carbon.Desktop.Scenes;

/// <summary>
/// Full-width Minecraft-inspired Play Multiplayer Server Browser (ADR-037, ADR-064): the server list page and the
/// form page.
/// </summary>
internal sealed class ServerSelectScene : PagedMenuScene
{
    private readonly ServerBrowser _browser;
    private readonly ServerListPage _list;
    private readonly ServerFormPage _form;

    public ServerSelectScene(MenuFlow flow)
        : base(nameof(ServerSelectScene), flow, "server")
    {
        _browser = new ServerBrowser(flow.Servers.Directory, flow.Entrance.Target, flow.Servers.Probe, flow.Servers.Nearby);
        ServerEntry entry = new();
        _list = new ServerListPage(flow, _browser, entry, this.Show);
        _form = new ServerFormPage(flow, _browser, entry, this.Show);
    }

    internal ServerListPage List => _list;

    internal ServerFormPage Form => _form;

    internal ServerBrowser Browser => _browser;

    /// <inheritdoc/>
    protected override IMenuPage ListPage => _list;

    /// <inheritdoc/>
    public override void Enter(SceneContext context)
    {
        base.Enter(context);
        if (_browser.IsUserListUnreadable)
        {
            this.Show(MenuStatus.Failed("multiplayer.status.read_failed"));
        }

        _browser.Check();

        // ADR-203 D11: heard only while this screen shows.
        this.Flow.Servers.Nearby?.Listen();
    }

    /// <inheritdoc/>
    public override void Leave(SceneContext context)
    {
        _browser.StopChecking();
        this.Flow.Servers.Nearby?.StopListening();
        base.Leave(context);
    }

    /// <inheritdoc/>
    protected override IMenuPage LoadForm()
    {
        _form.Load();
        return _form;
    }

    /// <inheritdoc/>
    protected override void UpdateMenu(SceneContext context, float dt)
    {
        _browser.Collect();
        base.UpdateMenu(context, dt);
    }

    /// <inheritdoc/>
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _browser.Dispose();
        }

        base.Dispose(disposing);
    }
}
