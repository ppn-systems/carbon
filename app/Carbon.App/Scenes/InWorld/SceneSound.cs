// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.App.Abstractions.World.Exploration;
using Carbon.App.Abstractions.World.Ports;
using Carbon.App.Audio;
using Carbon.App.Audio.Playback;
using Carbon.App.Hud.Composition;
using Carbon.App.Hud.Elements;
using Carbon.App.Rendering.Composition;
using Carbon.App.Gameplay.Audio;
using Carbon.App.Gameplay.Duels;
using Carbon.Graphics.Batching.Camera;

namespace Carbon.App.Scenes.InWorld;

/// <summary>How the world scene sounds: what is wired to the sound director, and what each frame tells it.</summary>
internal sealed class SceneSound
{
    private readonly IWorldTerrainView _terrain;
    private readonly Camera2D _camera;
    private readonly WorldSceneRenderer _world;
    private readonly WorldSoundProbe _probe;
    private readonly GameAudio _audio;
    private bool _held;

    public SceneSound(GameAudio audio, WorldSoundProbe probe, IWorldTerrainView terrain, Camera2D camera, WorldSceneRenderer world)
    {
        _audio = audio;
        _probe = probe;
        _terrain = terrain;
        _camera = camera;
        _world = world;
        this.Director = new WorldSoundDirector(audio);
        world.SoundSink = this.Director;
    }

    public WorldSoundDirector Director { get; }

    /// <summary>Lets the HUD's windows and the duels be heard.</summary>
    public void Hear(HudOverlay hud, DuelInteraction duels)
    {
        hud.ForgeWindow.Vfx.SfxCue += this.Director.OnForgeCue;
        hud.ForgeWindow.DrillCue += this.Director.OnForgeCue;
        hud.PlayerTradeWindow.SfxCue += this.Director.OnPlayerTradeCue;
        duels.FightStarted += this.Director.OnNotification;
        hud.CraftingTab.Asked += _probe.CraftAsked;
    }

    /// <summary>Stills the world's sounds while it stands, or lets them be heard again (ADR-199).</summary>
    public void Hold(bool held)
    {
        _held = held;
        _audio.HoldWorld(held);
    }

    /// <summary>Sounds a frame that shows the world, under the death screen and the pause menu too.</summary>
    public void Play(HudState state, DreadView dread, float dt)
    {
        if (_held)
        {
            return;
        }

        WorldSoundFrame frame = _probe.Read(state, _camera.Position, _world.NightFactor > 0.5f, _world.RainIntensity, _world.Feel.ReduceMotion, dt);
        frame.Dread = dread;
        this.Director.Update(in frame, _terrain.RemoteEntities, dt);
    }
}
