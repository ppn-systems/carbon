// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;
using Carbon.Configuration;
using Carbon.Configuration.Catalog;
using Carbon.Contracts.Entities.Growth;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Desktop.Hud.Character;
using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.Composition;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Testing;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>
/// What a click, Enter and Tab do on the character sheet, as before its parts were split (prompt 319). Controls are named,
/// not placed, so the answers hold when the sheet moves them.
/// </summary>
public sealed class CharacterSheetRecordTests : IDisposable
{
    private const int Width = 1280;
    private const int Height = 720;

    private readonly SyncedProgressionConfig _progression = new();
    private readonly SubstituteWorldSession _session = new();
    private readonly HudUiState _state = new();
    private readonly ManualClock _clock = new();
    private readonly HudOverlayRenderer _hud;

    public CharacterSheetRecordTests()
    {
        byte[] bytes = File.ReadAllBytes(RepositoryPaths.ConfigFile("progression.json"));
        _ = _progression.Apply(new ConfigCatalog(1, [new ConfigCatalogEntry("progression", ConfigContentHash.Compute(bytes), 1, bytes)]));
        _session.Inner.Progression.Returns(_progression);
        _session.Inner.LocalPlayerPower.Returns(1_000_000UL);
        _session.Inner.Growth.GetAttributePoints(PrimaryAttributeId.Attack).Returns(4U);
        _hud = new HudOverlayRenderer(_session, Substitute.For<IGraphicsDevice>(), new HudStores(string.Empty), Substitute.For<IVectorArtLibrary>(), _state);
        _hud.CharacterTab.Time = _clock;
    }

    public void Dispose()
    {
        _hud.Dispose();
        ((IAsyncDisposable)_session).DisposeAsync().AsTask().GetAwaiter().GetResult();
    }

    [Theory]
    [InlineData(10_000_000UL,
        "max_health:ask; max_mana:ask; attack:ask; spell_power:ask; defense:ask; magic_resist:ask; max_stamina:ask; critical:ask; agility:ask; " +
        "respec:respec; back:Inventory; close:closed")]
    [InlineData(150UL,
        "max_health:buy 0x1; max_mana:buy 1x1; attack:-; spell_power:-; defense:-; magic_resist:-; max_stamina:-; critical:-; agility:-; " +
        "respec:respec; back:Inventory; close:closed")]
    [InlineData(0UL,
        "max_health:-; max_mana:-; attack:-; spell_power:-; defense:-; magic_resist:-; max_stamina:-; critical:-; agility:-; " +
        "respec:respec; back:Inventory; close:closed")]
    public void Tab_WalksTheControls_AndEnterDoesWhatWasRecorded(ulong potential, string recorded)
    {
        _session.Inner.LocalPlayerPotential.Returns(potential);
        this.Open();
        HudFocusTargets targets = new();
        _hud.CharacterTab.CollectFocus(targets, _session, Width, Height);
        RectangleF[] stops = [.. Enumerable.Range(0, targets.Count).Select(i => targets[i])];
        StringBuilder answers = new();

        foreach (RectangleF stop in stops)
        {
            this.Open();
            Vector2 middle = WindowRecordStage.Middle(in stop);
            _ = answers.Append(answers.Length > 0 ? "; " : string.Empty).Append(Name(middle)).Append(':').Append(this.Press(middle));
        }

        answers.ToString().Should().Be(recorded);
    }

    [Fact]
    public void Clicks_OutsideTheControls_DoWhatWasRecorded()
    {
        _session.Inner.LocalPlayerPotential.Returns(10_000_000UL);
        CharacterSheetLayout layout = CharacterSheetLayout.For(Width, Height);

        this.Open();
        this.Press(WindowRecordStage.Middle(layout.LeftCard)).Should().Be("-");
        this.Open();
        this.Press(new Vector2(layout.RightCard.X + 40f, layout.AttributeRow(2).Y + 8f)).Should().Be("-");
        this.Open();
        this.Press(new Vector2(4f, 4f)).Should().Be("closed");
    }

    private static string Name(Vector2 at)
    {
        CharacterSheetLayout layout = CharacterSheetLayout.For(Width, Height);
        if (CharacterSheetModalWidget.TryHitTestStatPlusButton(at, Width, Height, out PrimaryAttributeId attribute))
        {
            return Snake(attribute);
        }

        return layout.RespecButton.Contains(at) ? "respec"
            : CharacterSheetModalWidget.TryHitTestCloseButton(at, Width, Height) ? "close" : "back";
    }

    private static string Snake(PrimaryAttributeId attribute) => string.Concat(
        attribute.ToString().Select((c, i) => char.IsUpper(c) && i > 0 ? "_" + char.ToLowerInvariant(c) : char.ToLowerInvariant(c).ToString()));

    private void Open()
    {
        _hud.CharacterTab.CloseCharacterUpgradePopup();
        _hud.CharacterTab.CloseCharacterRespecPopup();
        _state.Windows.Open(_hud.PlayerWindow);
        _hud.PlayerWindow.ActiveTab = PlayerModalTab.Character;
        _session.Inner.Growth.ClearReceivedCalls();
    }

    private string Press(Vector2 at)
    {
        HudWindowInput pointer = new(at, Width, Height);
        _ = _hud.CharacterTab.HandlePointer(_session, in pointer);
        _ = _hud.CharacterTab.HandleWheel(_session, in pointer, 1).Should().BeFalse();
        _hud.CharacterTab.HandleDrag(_session, in pointer);
        string? bought = _session.Inner.Growth.ReceivedCalls().Where(c => c.GetMethodInfo().Name == nameof(_session.Inner.Growth.TryAllocateCharacterPoint))
            .Select(c => $"buy {(ushort)c.GetArguments()[1]!}x{(ushort)c.GetArguments()[2]!}").FirstOrDefault();
        return bought
            ?? (_hud.CharacterTab.IsCharacterUpgradePopupOpen ? "ask"
            : _hud.CharacterTab.IsCharacterRespecPopupOpen ? "respec"
            : !_hud.PlayerWindow.IsOpen ? "closed"
            : _hud.PlayerWindow.ActiveTab == PlayerModalTab.Inventory ? "Inventory" : "-");
    }
}
