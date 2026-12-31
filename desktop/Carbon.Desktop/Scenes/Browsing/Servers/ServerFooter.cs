// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.Audio;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Ui.Menu.Widgets;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Scenes.Browsing.Servers;

/// <summary>The two button rows under the server list, and the ring of the page's stops.</summary>
internal sealed class ServerFooter
{
    private const float Width = 660f;

    private readonly MenuButton _join = new(GameText.Get("multiplayer.join"), MenuButtonStyle.Primary);
    private readonly MenuButton _direct = new(GameText.Get("multiplayer.direct_connect"), MenuButtonStyle.Secondary);
    private readonly MenuButton _add = new(GameText.Get("multiplayer.add"), MenuButtonStyle.Secondary);
    private readonly MenuButton _edit = new(GameText.Get("multiplayer.edit"), MenuButtonStyle.Secondary);
    private readonly MenuButton _delete = new(GameText.Get("multiplayer.delete"), MenuButtonStyle.Danger);
    private readonly MenuButton _refresh = new(GameText.Get("multiplayer.refresh"), MenuButtonStyle.Secondary);
    private readonly MenuButton _back = new(GameText.Get("login.back"), MenuButtonStyle.Secondary);

    /// <summary>
    /// <paramref name="mayChange"/> says whether Tab stops on Edit and Delete, <paramref name="mayJoin"/> whether it
    /// stops on Join.
    /// </summary>
    public ServerFooter(IUiSoundSink? sounds, Func<bool> mayChange, Func<bool> mayJoin) =>
        this.Ring = new MenuButtonRing<ServerStop>(
            sounds,
            new(ServerStop.List),
            new(ServerStop.Join, _join, Available: mayJoin),
            new(ServerStop.Direct, _direct),
            new(ServerStop.Add, _add),
            new(ServerStop.Edit, _edit, Available: mayChange),
            new(ServerStop.Delete, _delete, Available: mayChange),
            new(ServerStop.Refresh, _refresh),
            new(ServerStop.Back, _back));

    public MenuButtonRing<ServerStop> Ring { get; }

    public RectangleF DeleteBounds => _delete.Bounds;

    /// <summary>Gets the bottom of the lower row.</summary>
    public float Bottom => _back.Bounds.Bottom;

    /// <summary>Sets whether the server the buttons act on may be joined, and edited and deleted.</summary>
    public void Allow(bool mayChange, bool mayJoin)
    {
        _join.IsEnabled = mayJoin;
        _edit.IsEnabled = mayChange;
        _delete.IsEnabled = mayChange;
    }

    public void Layout(int width, float bandBottom)
    {
        float x = MathF.Floor((width - Width) * 0.5f);
        float row1Y = bandBottom + 8f;
        float row2Y = bandBottom + 50f;
        float topW = MathF.Floor((Width - 24f) / 3f);
        _join.Bounds = new RectangleF(x, row1Y, topW, 36f);
        _direct.Bounds = new RectangleF(x + topW + 12f, row1Y, topW, 36f);
        _add.Bounds = new RectangleF(x + ((topW + 12f) * 2f), row1Y, Width - ((topW + 12f) * 2f), 36f);

        float bottomW = MathF.Floor((Width - 36f) * 0.25f);
        _edit.Bounds = new RectangleF(x, row2Y, bottomW, 34f);
        _delete.Bounds = new RectangleF(x + bottomW + 12f, row2Y, bottomW, 34f);
        _refresh.Bounds = new RectangleF(x + ((bottomW + 12f) * 2f), row2Y, bottomW, 34f);
        _back.Bounds = new RectangleF(x + ((bottomW + 12f) * 3f), row2Y, Width - ((bottomW + 12f) * 3f), 34f);
    }
}
