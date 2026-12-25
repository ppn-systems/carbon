// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Ui.Menu.Widgets;

namespace Carbon.Desktop.Scenes.Browsing;

/// <summary>
/// One Tab stop of a page: its button, or how a stop without one shows the focus, and whether it can be stopped on.
/// </summary>
internal readonly record struct MenuStop<TStop>(TStop Id, MenuButton? Button = null, Action<bool>? Show = null, Func<bool>? Available = null)
    where TStop : struct, Enum;
