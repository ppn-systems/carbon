// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.Auction;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Mail;
using Carbon.Desktop.Gameplay.Input;
using Carbon.Desktop.Hud;
using Carbon.Desktop.Hud.Character;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Graphics.Windowing.Input;
using FluentAssertions;
using NSubstitute;
using Silk.NET.Input;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>A Backspace held down keeps deleting in every window's text field, not only in the chat line.</summary>
public sealed class HeldBackspaceTests : IDisposable
{
    private readonly SubstituteWorldSession _world = new();
    private readonly HudUiState _state = new();
    private readonly UiScaleState _ui = new(() => null);
    private readonly HudOverlayRenderer _hud;

    public HeldBackspaceTests() =>
        _hud = new HudOverlayRenderer(Substitute.For<IGraphicsDevice>(), string.Empty,
            Substitute.For<IVectorArtLibrary>(), _state, _ui, PlayerFiles.InMemory());

    public void Dispose()
    {
        _hud.Dispose();
        _ui.Dispose();
        ((IAsyncDisposable)_world).DisposeAsync().AsTask().GetAwaiter().GetResult();
    }

    [Theory]
    [InlineData("auction name")]
    [InlineData("auction price")]
    [InlineData("mail recipient")]
    [InlineData("mail message")]
    [InlineData("crafting search")]
    [InlineData("waystone name")]
    public void HeldFor_TwiceTheDelay_DeletesMoreThanOneLetter(string field)
    {
        TextFieldBuffer buffer = this.Open(field);
        buffer.IsFocused = true;
        for (int i = 0; i < 6; i++)
        {
            buffer.AppendChar('1').Should().BeTrue();
        }

        _hud.Input.TextField.Should().BeSameAs(buffer, "the window on top takes the typing");
        TextEntry entry = new(_world, _state, _hud.SettingsWindow, _hud.Input, new UiSettings());

        entry.Press(new EditingKeyPress(EditingKey.Backspace));
        bool[] down = new bool[512];
        down[(int)Key.Backspace] = true;
        entry.Step(new KeyboardSnapshot(down, new bool[512]), 0.016f);
        for (float held = 0f; held < KeyRepeat.Delay * 2f; held += 0.016f)
        {
            entry.Step(new KeyboardSnapshot(down, down), 0.016f);
        }

        buffer.Text.Length.Should().BeLessThan(4);
    }

    [Fact]
    public void KeyHeldFromBeforeTheChatLineOpened_DoesNotRepeatIntoIt()
    {
        TextEntry entry = new(_world, _state, _hud.SettingsWindow, _hud.Input, new UiSettings());
        bool[] down = new bool[512];
        down[(int)Key.Left] = true;
        entry.Step(new KeyboardSnapshot(down, new bool[512]), 0.016f);

        entry.Receive('/');
        for (float held = 0f; held < KeyRepeat.Delay * 2f; held += 0.016f)
        {
            entry.Step(new KeyboardSnapshot(down, down), 0.016f);
        }

        _state.Chat.Draft.Text.Should().Be("/");
        _state.Chat.Draft.Caret.Should().Be(1);
    }

    private TextFieldBuffer Open(string field)
    {
        switch (field)
        {
            case "auction name" or "auction price":
                _hud.AuctionWindow.Show(new AuctionContents(new AuctionTerms(5, 2, 1L, 1L, 100_000_000L, 10), 0, 0, [], [], []));
                return field == "auction name" ? _hud.AuctionWindow.View.Name : _hud.AuctionWindow.View.Price;
            case "mail recipient" or "mail message":
                _hud.MailWindow.Show(new MailContents(0, 0, [], 20L, 30L, 2, 100_000_000L));
                return field == "mail recipient" ? _hud.MailWindow.View.Recipient : _hud.MailWindow.View.Message;
            case "crafting search":
                _hud.PlayerWindow.ActiveTab = PlayerModalTab.Crafting;
                _hud.State.Windows.Open(_hud.PlayerWindow);
                return _hud.CraftingTab.Search;
            default:
                _hud.WaystoneWindow.Show("overworld", 1, 2);
                return _hud.WaystoneWindow.Name;
        }
    }
}
