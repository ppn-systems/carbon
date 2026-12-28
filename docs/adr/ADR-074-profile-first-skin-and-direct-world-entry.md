# ADR-074: Profile-First Skin & Direct World Entry (Single Character Per Account)

- **Date**: 2026-12-09
- **Status**: Accepted
- **Amends**:
  - [ADR-030](ADR-030-classless-empty-handed-start.md) (classless fresh-start retained; characters are previewed classless outside the world)
  - [ADR-042](ADR-042-data-driven-races-body-types-and-character-looks.md) (validated `CharacterLook` can be synced on world entry via `C2S.CharacterSelect`)
  - [ADR-064](ADR-064-offline-singleplayer-and-multiplayer-server-browser.md) (replaces the 4-slot character roster with direct entry from `StartScene` / `ProfileScene`)
  - [ADR-073](ADR-073-pre-release-protocol-version-baseline.md) (`WireProtocol.Version` remains `1` pre-release)
- **Update 2026-12-28**: the owner of a local world may have five characters ([ADR-204](ADR-204-several-heroes-one-home.md)). A server and a guest keep one.
- **Update 2026-12-25**: `CharacterStoreSql` is gone; `CharacterColumns` names the columns of a character and `SqlCharacterStore` writes `characters.appearance`.
- **Update 2026-12-25**: the profile of D1 is no longer a section of `settings.ini`: the hero's name and look are kept in `heroes.ini` beside it, one full key per line (`hero.name = kestrel`), and `HeroStore` reads and writes it. An older profile is not read.

## Context

Having a 4-slot `CharacterSelectScene` after Singleplayer world loading or Multiplayer login interrupted entry into gameplay and forced players to re-create a name and appearance for every world or server. Instead, Carbon adopts a Minecraft-style identity workflow:

1. Players customize their **hero name** and **skin (`CharacterLook`)** ahead of time from the Title Screen (`StartScene`), via a dedicated square **Skin / Profile** icon button positioned directly to the right of `Quit Game`.
2. Entering a Singleplayer world or signing in to a Multiplayer server skips character selection completely and spawns straight into the world.

## Decision

1. **D1 — Local Player Profile & Single Character Per Account**:
   - Store `[profile]` (`character_name`, `race_id`, `body_type`, `appearance_options`) in the user's `settings.ini` (`UiSettings`), defaulting to `"adventurer"` and the default Human look so first-time players can launch a world immediately without extra onboarding gates.
   - Restrict server accounts/worlds to `CharacterCreator.MaxCharactersPerAccount = 1`.
2. **D2 — Title Screen Skin Button & `ProfileScene`**:
   - Add a square vector icon button (`StartMenuAction.Profile`) outside the primary column to the right of `Quit Game` on `StartScene`, symmetric with the `Language` globe button to the left of `Options`.
   - `ProfileScene` provides the 4-direction live hero turntable (`CharacterStagePreview`), Hero Name input (`CharacterNameRules`), Race/Body/Appearance pickers driven by `races.json`, Randomize, Save, and Cancel.
3. **D3 — Direct World Entry & Retirement of 4-Slot Roster UI**:
   - Retire `CharacterSelectScene`, `CharacterRoster`, `CharacterRosterRequests`, `CharacterCreatorPanel`, and `CharacterSelectLayout`.
   - `HeroWorldEntry.EnterAsync` (the menu flow's way into the world) resolves the player's saved profile, auto-creates the account's single character when none exists, or enters the existing character immediately from `WorldLoadingScene`, `LoginScene`, `RegisterScene`, and `StartScene` auto sign-in.
4. **D4 — Automatic Skin Sync on World Entry**:
   - Extend `C2S.CharacterSelect` with optional `HasLook`, `RaceId`, `BodyType`, and `AppearanceOptions` fields (`SerializeOrder(1..4)`).
   - `IdentityHandlers.HandleCharacterSelectAsync` invokes `IAuthService.ApplyCharacterLookAsync`, validating the submitted `CharacterLook` against the server's `races.json` and persisting any change to `characters.appearance` via `CharacterStoreSql.UpdateSql` before entering the world.
