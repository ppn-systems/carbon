# 201 — One class for each way into an account

> **Type:** refactor
> **Scope:** server
> **Depends on:** 137, 153, 154, 168, 171, 190
> **ADR:** none (follows ADR-111)
> **Declared paths:**
> - `server/Carbon.Abstractions/Identity/**`
> - `server/Carbon.Application/Identity/**`
> - `server/Carbon.Handlers/Identity/**`
> - `server/Carbon.Host/Startup.cs`
> - `server/Carbon.Host/Composition/**`
> - `server/Carbon.Host/Program.cs`
> - `tests/server/Carbon.Host.Tests/**`
> - `tests/desktop/Carbon.Desktop.Tests/**`
> - `tests/architecture/Carbon.Architecture.Tests/**`

## Context

`server/Carbon.Application/Identity/AuthService.cs` (about 480 lines) has four jobs behind one interface with nine members: sign in (by password, by remembered token, alone in singleplayer), register, say whether a name exists, and list and make characters. Nine of its twelve constructor arguments are optional on the branch of prompt 137, and most are replaced in silence: shipped item rules, shipped progression, shipped races, a token store that does nothing, an own gate for attempts and an own gate for hashing. The field `_races` is never read. `RememberTokenIssuer.RevokeAccountAsync` has no caller. `server/Carbon.Handlers/Identity/IdentityHandlers` is one class in three partial files (544, 68 and 128 lines) with eleven opcodes: sign-in, tokens, password, profile status and characters. Partial files split the text, not the work. About 30 places in the tests construct `AuthService` by hand, and each builds all four jobs to test one.

The plan was made by reading the source of master and of the approved open branches; nothing was built for it. Check each statement about existing code before you act on it. Where the code differs, keep the intent and say so in the pull request.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

- `PasswordCheck` (`Application/Identity`) is the only class that compares a password. An unknown name takes as long as a wrong password. The order of checks stays as prompts 153 and 190 leave it: limits, ban, hash.
- `AccountSignIn` signs in by password and by remembered token. `SingleplayerAccounts` makes and signs in the only account of a singleplayer world. `AccountRegistration` registers and says whether a name exists (`CheckProfileStatusAsync`). `AccountCharacters` lists, makes and finds the characters of an account; `CharacterCreator` stays its helper.
- `IAccountSignIn`, `IAccountRegistration` and `IAccountCharacters` in `Carbon.Abstractions/Identity` take the place of `IAuthService`. They are needed because the handlers stand in another project.
- No optional constructor argument. The silent replacements, the null token store, the field `_races` and `RememberTokenIssuer.RevokeAccountAsync` go. `Program.cs` hands in what it hands in today.
- One handler class per way: `SignInHandlers` (0x0101, 0x0102, 0x0106, 0x0108), `RememberTokenHandlers` (0x0107, 0x0109), `PasswordHandlers` (0x010B), `ProfileStatusHandlers` (0x010A), `CharacterHandlers` (0x0103, 0x0104, 0x0105). `IdentityHandlers` with its partial files goes.
- `SignInCompletion` does what follows a right answer: the group of signed-in connections and the reply. Register, sign-in and token use it. `LoopbackRule` says whether a singleplayer server may accept an address.
- The attributes for opcode, permission, limit and timeout are copied without a change. The replies and their order stay the same.
- The tests build these services through one builder in `tests/server/Carbon.Host.Tests`.
- No packet, text or limit changes. The stored password, its renewal, the cached account and the ban belong to prompt 190, the limits to prompt 153. Keep their tests green.

## Tasks

1. Write first on the old code: a table of sign-in answers (unknown name, wrong password, banned, kicked, address locked, hash gate full, server closing, singleplayer) with the number of hashes made for each; and the replies of each of the eleven opcodes in their order.
2. `PasswordCheck`, `AccountSignIn` and `SingleplayerAccounts`.
3. `AccountRegistration` and `AccountCharacters`; delete `AuthService` and `IAuthService`.
4. The handler classes, `SignInCompletion` and `LoopbackRule`; map them in `HostStartupBindings`.
5. The builder for the tests; delete the constructions by hand.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111): a rule stands once and in the engine when both sides need it; a class takes in its constructor only what it calls, as concrete types unless two consumers need an interface; more partial files are not a split.
- Old code goes in the same commit that replaces it. No forwarding member, no `Obsolete`, no fallback, no setting or data format kept for an older version.
- Behaviour stays the same unless a decision above names the change. Today: `IdentityHandlersRegisterTests`, `SingleplayerHostAuthTests`, `ServerLayerArchitectureTests`, `PasswordChangeTests`, `RememberTokenTests`, `KickedReconnectTests`, the tests of prompts 137, 153, 154 and 190 about sign-in, and `OpcodeWiringTests`, `HandlerContextTests` and `MutationReplyFilterTests` in the architecture tests. Written first: the tables of task 1.
- Zero warnings, no suppression, no new package, no new project or layer edge, nothing allocated on a hot path.
- Keep out: Stores and schemas, password hashing, the client, the world, every other handler.
- Beside this prompt may run: Every other prompt of this list.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, a double, composition, an allowlist) is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of an unfinished push with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] Each test named as written first exists, was green on the old code and is green on the new code.
- [ ] A test you added fails when the rule it covers is broken; say how you tried it.
- [ ] The pull request shows a table of the types before and after with their lines, and lists what differs from this prompt and what was not run.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- The other packages of this round. Faults you find on the way: fix them only when this change needs it, else list them in the pull request.
