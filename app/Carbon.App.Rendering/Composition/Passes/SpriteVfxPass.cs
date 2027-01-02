// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.App.Abstractions.Audio;
using Carbon.App.Abstractions.Configuration;
using Carbon.App.Abstractions.Events;
using Carbon.App.Abstractions.World.Ports;
using Carbon.App.Rendering.Common.LightingAndWeather;
using Carbon.App.Rendering.Effects.Sheets;
using Carbon.App.Rendering.World.Frame;
using Carbon.Contracts.Entities.Attacks;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.OpenGL.Abstractions;

namespace Carbon.App.Rendering.Composition.Passes;

/// <summary>The sprite effects and their sheets: loaded before or when they are needed, drawn under and over the lighting.</summary>
internal sealed class SpriteVfxPass(IGraphicsDevice device, ResourceRoots resources) : IDisposable
{
    private readonly SpriteVfxLayer _layer = new();
    private readonly SheetForecast _forecast = new();
    private SpriteVfxLibrary? _library;
    private string[] _directories = [];
    private bool _presented;

    public IWorldSoundSink? SoundSink
    {
        set => _layer.SoundSink = value;
    }

    /// <summary>Takes the sheets of the mods; loads them again if they were loaded.</summary>
    public void UseDirectories(string[] directories)
    {
        _directories = directories;
        if (_library is not null)
        {
            _library.Dispose();
            _library = this.Load();
        }
    }

    /// <summary>Drops every sheet playing.</summary>
    public void Forget() => _layer.Forget();

    /// <summary>Waits for every requested sheet to finish reading and uploads it (tests).</summary>
    internal void WaitForAsked() => _library?.WaitForAsked();

    /// <summary>Indexes the sheets.</summary>
    public void CreateResources() => _library = this.Load();

    public void Update(IWorldTerrainView terrain, IWorldCombatView combat, ICombatEventFeed events, float dt)
    {
        if (_library is null)
        {
            return;
        }

        _library.Upload();
        if (_presented)
        {
            // Before the first frame is presented, which size of a sheet will be drawn is not known.
            _forecast.Ask(terrain, combat, _library, _layer.Presentation.ArtPixel > 0f);
        }

        _layer.Update(terrain, events, _library, dt);
    }

    /// <summary>Has a sheet read before it is needed.</summary>
    public void Prepare(VfxClipId clip) => _ = _library?.Request(clip, _layer.Presentation.ArtPixel > 0f, out _);

    /// <summary>Starts an effect that no event of the feed asks for, as a blast's.</summary>
    public void Play(in WorldVfxEvent effect)
    {
        if (_library is not null)
        {
            _layer.Play(in effect, _library);
        }
    }

    /// <summary>Tells how this frame is presented.</summary>
    public void Present(bool reduceFlashes, float artPixel)
    {
        _layer.Presentation = new VfxPresentation(reduceFlashes, artPixel);
        _presented = true;
    }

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

    private SpriteVfxLibrary Load()
    {
        SpriteVfxLibrary library = SpriteVfxLibrary.Load(device, resources, _directories);
        _forecast.Forget();

        // The two warnings of an elite's blow are small, and may not come late.
        _ = library.Request(VfxClipId.SymbolWarningSmall, pixelArt: false, out _);
        _ = library.Request(VfxClipId.ChargeUpSmall, pixelArt: false, out _);
        return library;
    }
}
