// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Abstractions.Audio;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Desktop.Rendering.Effects;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.OpenGL.Abstractions;

namespace Carbon.Desktop.Rendering.World.Passes;

/// <summary>The sprite effects and their sheets: loaded on the first draw, drawn under and over the lighting.</summary>
internal sealed class SpriteVfxPass(IGraphicsDevice device) : IDisposable
{
    private readonly SpriteVfxLayer _layer = new();
    private SpriteVfxLibrary? _library;
    private string[] _directories = [];

    public IWorldSoundSink? SoundSink
    {
        set => _layer.SoundSink = value;
    }

    /// <summary>Gets the box of the hero's status badge as the last frame drew it.</summary>
    public RectangleF HeroBadgeBox => _layer.HeroBadgeBox;

    /// <summary>Takes the sheets of the mods; loads them again if they were loaded.</summary>
    public void UseDirectories(string[] directories)
    {
        _directories = directories;
        if (_library is not null)
        {
            _library.Dispose();
            _library = SpriteVfxLibrary.Load(device, _directories);
        }
    }

    /// <summary>Drops every sheet playing.</summary>
    public void Forget() => _layer.Forget();

    /// <summary>Loads the sheets.</summary>
    public void CreateResources() => _library = SpriteVfxLibrary.Load(device, _directories);

    public void Update(IWorldReadModel world, float dt)
    {
        if (_library is not null)
        {
            _layer.Update(world, _library, dt);
        }
    }

    /// <summary>Tells how this frame is presented.</summary>
    public void Present(bool reduceFlashes, float artPixel) => _layer.Presentation = new VfxPresentation(reduceFlashes, artPixel);

    /// <summary>Draws what the lighting darkens and adds what the effects light up.</summary>
    public void DrawUnder(SpriteBatch? sprites, in WorldFrame frame, List<PointLight> lights)
    {
        if (sprites is not null && _library is not null)
        {
            Matrix4x4 viewProj = frame.ViewProj;
            _layer.Draw(sprites, _library, in viewProj, additivePass: false);
            _layer.AppendLights(lights, _library);
        }
    }

    /// <summary>Draws what glows over the lighting.</summary>
    public void DrawOver(SpriteBatch? sprites, in WorldFrame frame)
    {
        if (sprites is not null && _library is not null)
        {
            Matrix4x4 viewProj = frame.ViewProj;
            _layer.Draw(sprites, _library, in viewProj, additivePass: true);
        }
    }

    /// <inheritdoc/>
    public void Dispose() => _library?.Dispose();
}
