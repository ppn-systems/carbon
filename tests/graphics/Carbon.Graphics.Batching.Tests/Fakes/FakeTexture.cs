// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Graphics.OpenGL.Abstractions;

namespace Carbon.Graphics.Batching.Tests.Fakes;

/// <summary>A texture that only tells the recording GL which one was bound.</summary>
internal sealed class FakeTexture(FrameGl frame, uint handle, uint width, uint height) : ITexture
{
    public uint Handle { get; } = handle;

    public uint Width { get; } = width;

    public uint Height { get; } = height;

    public void Bind(int unit = 0) => frame.BoundTexture = this.Handle;

    public void Dispose()
    {
    }
}
