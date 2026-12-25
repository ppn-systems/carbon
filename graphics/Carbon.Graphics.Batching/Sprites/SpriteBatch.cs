// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Shaders;
using Carbon.Graphics.Batching.Vertices;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Graphics.OpenGL.Buffers;
using Carbon.Graphics.OpenGL.States;
using Silk.NET.OpenGL;
using VertexArray = Carbon.Graphics.OpenGL.Buffers.VertexArray;

namespace Carbon.Graphics.Batching.Sprites;

/// <summary>
/// High-performance 2D/2.5D batch renderer optimizing sprite draws via dynamic quad streaming and Y-sorting.
/// </summary>
public sealed class SpriteBatch : IDisposable
{
    private const int MaxBatchItems = 4096;
    private const int VerticesPerItem = 4;
    private const int IndicesPerItem = 6;
    private const int MaxVertices = MaxBatchItems * VerticesPerItem;
    private const int MaxIndices = MaxBatchItems * IndicesPerItem;

    private readonly IGraphicsDevice _device;
    private readonly GlStateCache _stateCache;
    private readonly VertexBuffer<Vertex2D> _vbo;
    private readonly IndexBuffer _ebo;
    private readonly VertexArray _vao;
    private readonly IShader _shader;
    private readonly int _viewProjLocation;

    private readonly SpriteBatchItem[] _items = new SpriteBatchItem[MaxBatchItems];
    private readonly Vertex2D[] _vertexScratch = new Vertex2D[MaxVertices];
    private readonly int[] _sortIndices = new int[MaxBatchItems];
    private int _itemCount;

    private bool _hasBegun;
    private DepthSortMode _sortMode;
    private BlendState _blendState;
    private Matrix4x4 _transformMatrix;
    private Matrix4x4 _lastViewProj;
    private bool _hasViewProj;
    private bool _disposed;

    /// <summary>
    /// Initializes a new instance of the <see cref="SpriteBatch"/> class.
    /// </summary>
    /// <param name="device">The graphics device used for rendering.</param>
    public SpriteBatch(IGraphicsDevice device)
    {
        _device = device ?? throw new ArgumentNullException(nameof(device));
        _stateCache = device.StateCache ?? throw new ArgumentException("The graphics device must expose a valid StateCache.", nameof(device));

        _shader = BuiltinShaders.CreateSpriteShader(device.Gl, _stateCache);
        _viewProjLocation = _shader.GetUniformLocation("uViewProjection");
        int textureLocation = _shader.GetUniformLocation("uTexture");
        if (textureLocation != -1)
        {
            _shader.SetUniform(textureLocation, 0);
        }

        // Unbind any active VAO before allocating GPU buffers so GL_ELEMENT_ARRAY_BUFFER state cannot leak.
        _stateCache.BindVertexArray(0);

        _vbo = new VertexBuffer<Vertex2D>(device.Gl, _stateCache, MaxVertices, BufferUsage.DynamicDraw);
        _ebo = new IndexBuffer(device.Gl, _stateCache, MaxIndices, DrawElementsType.UnsignedShort, BufferUsage.StaticDraw);
        _vao = new VertexArray(device.Gl, _stateCache);

        _vao.AttachVertexBuffer(_vbo, Vertex2D.Layout);
        _vao.AttachIndexBuffer(_ebo);

        this.InitializeIndexBuffer();
        _stateCache.BindVertexArray(0);
    }

    /// <summary>
    /// Begins a sprite batch rendering pass with specified sort mode, blending and transformation.
    /// </summary>
    /// <param name="sortMode">The order the sprites are drawn in.</param>
    /// <param name="blendState">The blend state, or null to use standard non-premultiplied alpha.</param>
    /// <param name="transformMatrix">Transformation matrix (typically from <see cref="Camera.Camera2D.ViewProjectionMatrix"/>).</param>
    public void Begin(
        DepthSortMode sortMode = DepthSortMode.Immediate,
        BlendState? blendState = null,
        in Matrix4x4? transformMatrix = null)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (_hasBegun)
        {
            throw new InvalidOperationException("SpriteBatch.Begin cannot be called again before End is called.");
        }

        _itemCount = 0;
        _sortMode = sortMode;
        _blendState = blendState ?? BlendState.NonPremultiplied;
        _transformMatrix = transformMatrix ?? Matrix4x4.Identity;
        _hasBegun = true;
    }

    /// <summary>
    /// Enqueues a sprite for rendering into a target destination rectangle.
    /// </summary>
    /// <param name="texture">The GPU texture to draw.</param>
    /// <param name="destinationRectangle">The world rectangle where the sprite will be drawn.</param>
    /// <param name="color">The tint color, or white if omitted.</param>
    public void Draw(ITexture texture, in RectangleF destinationRectangle, ColorRgba? color = null)
    {
        ArgumentNullException.ThrowIfNull(texture, nameof(texture));
        this.Draw(
            texture,
            new Vector2(destinationRectangle.X, destinationRectangle.Y),
            null,
            color ?? ColorRgba.White,
            0f,
            Vector2.Zero,
            new Vector2(destinationRectangle.Width / MathF.Max(1f, texture.Width), destinationRectangle.Height / MathF.Max(1f, texture.Height)),
            destinationRectangle.Bottom);
    }

    /// <summary>
    /// Enqueues a sprite with a source rectangle, rotation, origin, scale and foot Y.
    /// </summary>
    /// <param name="texture">The GPU texture to draw.</param>
    /// <param name="position">The anchor position in world space.</param>
    /// <param name="sourceRectangle">Source pixel rectangle on the texture, or null for the full texture.</param>
    /// <param name="color">The tint color.</param>
    /// <param name="rotation">Rotation in radians.</param>
    /// <param name="origin">The rotation and scale pivot point in local texture pixels.</param>
    /// <param name="scale">Horizontal and vertical scale multipliers.</param>
    /// <param name="footY">The world Y position of the character's feet or base used for 2.5D Y-sorting.</param>
    public void Draw(
        ITexture texture,
        Vector2 position,
        RectangleF? sourceRectangle,
        ColorRgba color,
        float rotation,
        Vector2 origin,
        Vector2 scale,
        float footY = 0f)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (!_hasBegun)
        {
            throw new InvalidOperationException("SpriteBatch.Draw must be called between Begin and End.");
        }

        ArgumentNullException.ThrowIfNull(texture, nameof(texture));

        if (_itemCount >= MaxBatchItems)
        {
            this.Flush();
        }

        float texW = texture.Width;
        float texH = texture.Height;

        RectangleF src = sourceRectangle ?? new RectangleF(0f, 0f, texW, texH);

        // Normalized texture coordinates
        float u0 = src.X / texW;
        float v0 = src.Y / texH;
        float u1 = (src.X + src.Width) / texW;
        float v1 = (src.Y + src.Height) / texH;

        // Compute local quad corner offsets relative to origin
        float w = src.Width * scale.X;
        float h = src.Height * scale.Y;
        float ox = origin.X * scale.X;
        float oy = origin.Y * scale.Y;

        float p0x = -ox;
        float p0y = -oy;
        float p1x = w - ox;
        float p1y = -oy;
        float p2x = w - ox;
        float p2y = h - oy;
        float p3x = -ox;
        float p3y = h - oy;

        if (rotation != 0.0f)
        {
            float cos = MathF.Cos(rotation);
            float sin = MathF.Sin(rotation);

            float r0x = (p0x * cos) - (p0y * sin);
            float r0y = (p0x * sin) + (p0y * cos);
            float r1x = (p1x * cos) - (p1y * sin);
            float r1y = (p1x * sin) + (p1y * cos);
            float r2x = (p2x * cos) - (p2y * sin);
            float r2y = (p2x * sin) + (p2y * cos);
            float r3x = (p3x * cos) - (p3y * sin);
            float r3y = (p3x * sin) + (p3y * cos);

            p0x = r0x;
            p0y = r0y;
            p1x = r1x;
            p1y = r1y;
            p2x = r2x;
            p2y = r2y;
            p3x = r3x;
            p3y = r3y;
        }

        ref SpriteBatchItem item = ref _items[_itemCount++];
        uint packedColor = color.PackedValue;

        item.VertexTL = new Vertex2D(position.X + p0x, position.Y + p0y, 0f, packedColor, u0, v0);
        item.VertexTR = new Vertex2D(position.X + p1x, position.Y + p1y, 0f, packedColor, u1, v0);
        item.VertexBR = new Vertex2D(position.X + p2x, position.Y + p2y, 0f, packedColor, u1, v1);
        item.VertexBL = new Vertex2D(position.X + p3x, position.Y + p3y, 0f, packedColor, u0, v1);
        item.Texture = texture;

        item.FootY = footY == 0f ? position.Y + p2y : footY;
    }

    /// <summary>
    /// Flushes all queued sprites to the GPU and renders the batch.
    /// </summary>
    public void Flush()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (!_hasBegun)
        {
            throw new InvalidOperationException("SpriteBatch.Flush must be called between Begin and End.");
        }

        if (_itemCount == 0)
        {
            return;
        }

        _shader.Bind();
        if (_viewProjLocation != -1 && (!_hasViewProj || _lastViewProj != _transformMatrix))
        {
            _shader.SetUniform(_viewProjLocation, in _transformMatrix);
            _lastViewProj = _transformMatrix;
            _hasViewProj = true;
        }

        _stateCache.SetBlendState(in _blendState);
        _vao.Bind();

        if (_sortMode == DepthSortMode.Immediate)
        {
            this.RenderUnsorted();
        }
        else
        {
            this.RenderSorted();
        }

        _itemCount = 0;
    }

    /// <summary>
    /// Ends the current sprite batch rendering pass, flushing all remaining sprites.
    /// </summary>
    public void End()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (!_hasBegun)
        {
            throw new InvalidOperationException("SpriteBatch.End called without matching Begin.");
        }

        this.Flush();
        _hasBegun = false;
    }

    private void RenderUnsorted()
    {
        for (int i = 0; i < _itemCount; i++)
        {
            int vBase = i * VerticesPerItem;
            _vertexScratch[vBase + 0] = _items[i].VertexTL;
            _vertexScratch[vBase + 1] = _items[i].VertexTR;
            _vertexScratch[vBase + 2] = _items[i].VertexBR;
            _vertexScratch[vBase + 3] = _items[i].VertexBL;
        }

        _vbo.ReplaceData(_vertexScratch.AsSpan(0, _itemCount * VerticesPerItem));

        int batchStart = 0;
        ITexture? currentTexture = null;

        for (int i = 0; i < _itemCount; i++)
        {
            ITexture itemTexture = _items[i].Texture;
            if (currentTexture is null)
            {
                currentTexture = itemTexture;
            }
            else if (currentTexture.Handle != itemTexture.Handle)
            {
                this.DrawIndexedRange(batchStart, i - batchStart, currentTexture);
                currentTexture = itemTexture;
                batchStart = i;
            }
        }

        if (currentTexture is not null && _itemCount > batchStart)
        {
            this.DrawIndexedRange(batchStart, _itemCount - batchStart, currentTexture);
        }
    }

    private void RenderSorted()
    {
        for (int i = 0; i < _itemCount; i++)
        {
            _sortIndices[i] = i;
        }

        _sortIndices.AsSpan(0, _itemCount).Sort(new SpriteItemComparer(_items));

        for (int i = 0; i < _itemCount; i++)
        {
            int itemIndex = _sortIndices[i];
            int vBase = i * VerticesPerItem;
            _vertexScratch[vBase + 0] = _items[itemIndex].VertexTL;
            _vertexScratch[vBase + 1] = _items[itemIndex].VertexTR;
            _vertexScratch[vBase + 2] = _items[itemIndex].VertexBR;
            _vertexScratch[vBase + 3] = _items[itemIndex].VertexBL;
        }

        _vbo.ReplaceData(_vertexScratch.AsSpan(0, _itemCount * VerticesPerItem));

        int batchStart = 0;
        ITexture? currentTexture = null;

        for (int i = 0; i < _itemCount; i++)
        {
            ITexture itemTexture = _items[_sortIndices[i]].Texture;
            if (currentTexture is null)
            {
                currentTexture = itemTexture;
            }
            else if (currentTexture.Handle != itemTexture.Handle)
            {
                this.DrawIndexedRange(batchStart, i - batchStart, currentTexture);
                currentTexture = itemTexture;
                batchStart = i;
            }
        }

        if (currentTexture is not null && _itemCount > batchStart)
        {
            this.DrawIndexedRange(batchStart, _itemCount - batchStart, currentTexture);
        }
    }

    private void DrawIndexedRange(int itemStart, int itemCount, ITexture texture)
    {
        texture.Bind(0);
        uint indexCount = (uint)(itemCount * IndicesPerItem);
        _device.DrawElements(PrimitiveType.Triangles, indexCount, DrawElementsType.UnsignedShort, (nuint)(itemStart * IndicesPerItem * sizeof(ushort)));
    }

    private void InitializeIndexBuffer()
    {
        ushort[] indices = new ushort[MaxIndices];
        for (int i = 0, v = 0; i < MaxIndices; i += IndicesPerItem, v += VerticesPerItem)
        {
            indices[i + 0] = (ushort)(v + 0);
            indices[i + 1] = (ushort)(v + 1);
            indices[i + 2] = (ushort)(v + 2);
            indices[i + 3] = (ushort)(v + 2);
            indices[i + 4] = (ushort)(v + 3);
            indices[i + 5] = (ushort)(v + 0);
        }

        _ebo.SetData(indices);
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        if (!_disposed)
        {
            _itemCount = 0;
            _hasBegun = false;
            Array.Clear(_items, 0, _items.Length);
            _vbo.Dispose();
            _ebo.Dispose();
            _vao.Dispose();
            _shader.Dispose();
            _disposed = true;
            GC.SuppressFinalize(this);
        }
    }

    private readonly struct SpriteItemComparer : System.Collections.Generic.IComparer<int>
    {
        private readonly SpriteBatchItem[] _items;

        public SpriteItemComparer(SpriteBatchItem[] items) => _items = items;

        public int Compare(int x, int y)
        {
            int cmp = _items[x].FootY.CompareTo(_items[y].FootY);
            return cmp != 0 ? cmp : x.CompareTo(y);
        }
    }
}
