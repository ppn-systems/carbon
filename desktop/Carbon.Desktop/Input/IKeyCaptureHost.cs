// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Input;

/// <summary>A scene with a Controls page: while it waits for a key, no shortcut may read that key.</summary>
internal interface IKeyCaptureHost
{
    bool IsCapturingKey { get; }
}
