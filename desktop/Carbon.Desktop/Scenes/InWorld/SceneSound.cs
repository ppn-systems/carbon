// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Audio;
using Carbon.Desktop.Gameplay.Audio;
using Carbon.Desktop.Gameplay.Duels;
using Carbon.Desktop.Hud;
using Carbon.Desktop.Rendering.World;
using Carbon.Graphics.Batching.Camera;

namespace Carbon.Desktop.Scenes.InWorld;

/// <summary>How the world scene sounds: what is wired to the sound director, and what each frame tells it.</summary>
internal sealed class SceneSound
{
    private readonly IWorldSession _session;
    private readonly Camera2D _camera;
    private readonly WorldSceneRenderer _world;
    private readonly WorldSoundProbe _probe = new();

    public SceneSound(GameAudio audio, IWorldSession session, Camera2D camera, WorldSceneRenderer world)
    {
        _session = session;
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
        hud.CraftingTab.Asked += recipe => _probe.CraftAsked(_session, recipe);
    }

    /// <summary>Sounds a frame that shows the world, under the death screen and the pause menu too.</summary>
    public void Play(HudUiState state, float dt)
    {
        WorldSoundFrame frame = _probe.Read(_session, state, _camera.Position, _world.NightFactor > 0.5f, _world.RainIntensity, _world.Feel.ReduceMotion, dt);
        this.Director.Update(in frame, _session.RemoteEntities, dt);
    }
}
