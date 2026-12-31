// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Audio;
using Carbon.Desktop.Audio.Playback;
using Carbon.Desktop.Gameplay.Audio;
using Carbon.Desktop.Gameplay.Duels;
using Carbon.Desktop.Hud.Composition;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Rendering.Composition;
using Carbon.Graphics.Batching.Camera;

namespace Carbon.Desktop.Scenes.InWorld;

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
    public void Hear(HudOverlayRenderer hud, DuelInteraction duels)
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
    public void Play(HudUiState state, float dt)
    {
        if (_held)
        {
            return;
        }

        WorldSoundFrame frame = _probe.Read(state, _camera.Position, _world.NightFactor > 0.5f, _world.RainIntensity, _world.Feel.ReduceMotion, dt);
        this.Director.Update(in frame, _terrain.RemoteEntities, dt);
    }
}
