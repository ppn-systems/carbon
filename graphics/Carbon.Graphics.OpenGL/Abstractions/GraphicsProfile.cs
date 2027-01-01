// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Graphics.OpenGL.Abstractions;

/// <summary>The kind of OpenGL context the game draws with, chosen by the window that makes it (ADR-221 D6).</summary>
public enum GraphicsProfile
{
    /// <summary>OpenGL 3.3 core, what the PC draws with.</summary>
    Core33,

    /// <summary>OpenGL ES 3.0, what a phone draws with.</summary>
    Es30,
}
