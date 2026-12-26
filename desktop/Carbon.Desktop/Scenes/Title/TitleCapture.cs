// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Graphics.Scenes.Base;

namespace Carbon.Desktop.Scenes.Title;

/// <summary>Starts the scene a capture asks for, if one is being taken; returns whether it did.</summary>
internal delegate bool TitleCapture(out Func<GameScene>? scene);
