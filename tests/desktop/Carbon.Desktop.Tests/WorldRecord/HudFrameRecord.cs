// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Numerics;
using System.Text;
using Carbon.Contracts.Common;
using Carbon.Contracts.Items;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.PlayerTrade;
using Carbon.Desktop.Abstractions.World.Trading;
using Carbon.Desktop.Hud;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.OpenGL.Device;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests.WorldRecord;

/// <summary>Temporary: writes a hash of whole HUD frames of a list of cases to the file CARBON_HUD_RECORD_OUT names.</summary>
[Collection("GameText")]
public sealed class HudFrameRecord : IDisposable
{
    private const int Width = 1280;
    private const int Height = 720;
    private const float Step = 1f / 60f;

    private readonly ILocalizer _previous = GameText.Current;
    private readonly StringBuilder _record = new();

    public void Dispose() => GameText.Current = _previous;

    [Fact]
    public void Record()
    {
        string? path = Environment.GetEnvironmentVariable("CARBON_HUD_RECORD_OUT");
        if (path is null)
        {
            return;
        }

        GameText.Current = EnglishText.Create();
        this.Case("alone", (_, _) => { });
        this.Case("notices", (hud, _) =>
        {
            hud.PushNotification("A first notice");
            hud.PushNotification("A second notice", NoticeTone.Warning);
        });
        this.Case("bag", (hud, _) => hud.State.Windows.Open(hud.PlayerWindow));
        this.Case("settings", (hud, _) => hud.OpenSettings());
        this.Case("quests", (hud, _) => hud.State.Windows.Open(hud.QuestWindow));
        this.Case("codex", (hud, _) => hud.State.Windows.Open(hud.CodexWindow));
        this.Case("social", (hud, _) => hud.State.Windows.Open(hud.SocialWindow));
        this.Case("world_map", (hud, _) => hud.State.Windows.Open(hud.WorldMapWindow));
        this.Case("pets", (hud, _) => hud.State.Windows.Open(hud.PetsWindow));
        this.Case("trader", (hud, _) => hud.TradeWindow.Show(new TraderView(
            2UL, default, 1L, DateTimeOffset.UtcNow.AddDays(3650), [2, 3, 4], [10, 20, 30], [5, 5, 5], [5, 4, 3], [2, 3], [1, 2], CanRepair: true)));
        this.Case("player_trade", (hud, _) => hud.PlayerTradeWindow.Show(new PlayerTradeView(
            1U, PlayerTradePhase.Open, 1UL, "Ally", 1U, DateTimeOffset.UtcNow, false, false, false, false, 100L, 200L, [], [])));
        this.Case("chat_menu", (hud, _) => hud.State.Chat.Menu.Open("Ann", new Vector2(100f, 100f)));
        this.Case("dead", (_, world) => world.Death = Dead());
        this.Case("dead_in_rift", (_, world) =>
        {
            world.Death = Dead();
            world.RiftState = world.RiftState with { Phase = (RiftPhase)2 };
        });
        File.WriteAllText(path, _record.ToString());
    }

    private static IDeathSession Dead()
    {
        IDeathSession death = Substitute.For<IDeathSession>();
        death.View.Returns(new DeathView(DeathCause.Starvation, 0, null, 500L));
        return death;
    }

    private void Case(string name, Action<HudOverlayRenderer, StillWorld> arrange)
    {
        StillWorld world = new();
        using GraphicsDevice device = new(WorldFrameRecorder.Create());
        using SpriteBatch sprites = new(device);
        using HudOverlayRenderer hud = new(device, string.Empty, VectorArtLibrary.LoadOrDefault());
        world.StandHero(world.LocalPlayerInterpolatedPosition);
        void Frame()
        {
            hud.Update(world, Width, Height, Step);
            hud.Render(world, sprites, Width, Height, Step);
        }

        Frame();
        arrange(hud, world);
        for (int i = 0; i < 240; i++)
        {
            Frame();
        }

        for (int i = 0; i < 3; i++)
        {
            _record.Append(name).Append(' ').Append(i).Append(' ').AppendLine(WorldFrameRecorder.Record(Frame));
        }
    }
}
