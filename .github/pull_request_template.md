## Summary

<!-- Briefly describe what this PR implements, fixes, or refactors. -->

---

## Type of Change

<!-- Labels are applied automatically; check an item below only when overriding the title prefix. -->
- [ ] Feature (`feature`)
- [ ] Bug fix (`bug`)
- [ ] Performance / NativeAOT (`performance`)
- [ ] Refactor (`refactor`)
- [ ] CI / Build (`ci` / `build`)
- [ ] Documentation / ADR (`documentation`)
- [ ] Tests (`test`)
- [ ] Security (`security`)
- [ ] Breaking change (`breaking-change`)

---

## How to Test

1. 
2. 
3. 

---

## Checklist (Carbon Standards)

- [ ] Zero errors and zero warnings under Release build (`TreatWarningsAsErrors`).
- [ ] Layer boundaries preserved (`contracts` → `engine` → `graphics` / `server`; `graphics` → `app` → `desktop`).
- [ ] Hot paths (tick loop, packet dispatch, rendering) avoid per-frame/per-tick heap allocations.
- [ ] Architecture tests pass (`dotnet test tests/architecture/Carbon.Architecture.Tests/Carbon.Architecture.Tests.csproj -c Release`).
- [ ] (If breaking wire protocol / architecture) Added or updated ADR in `docs/adr/`.
