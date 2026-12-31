# ADR-219: Nalix.Rbac 14.4.6 và bỏ tầng RBAC tự viết

- **Date**: 2026-12-31
- **Status**: Accepted
- **Scope**: `server`, `resources/config`, `tests`, `docs`
- **Amends**: [ADR-065](ADR-065-slash-commands-and-rbac.md), [ADR-137](ADR-137-an-owner-is-never-a-stranger.md)

## Context

Hệ thống RBAC của máy chủ ([ADR-065](ADR-065-slash-commands-and-rbac.md), [ADR-137](ADR-137-an-owner-is-never-a-stranger.md)) đang tự viết lại bộ biên dịch `roles.json` (`RoleCatalogCompiler`), kiểu `CompiledRole`, `RoleCatalog` / `IRoleCatalog`, `RoleCommandAuthorization` / `ICommandAuthorization`, `TransportPrivilegeSink` / `IConnectionPrivilegeSink`, và chỉ kiểm tra thứ hạng tuyến tính (`Priority > target.Priority`) nên chưa chặn leo thang quyền ngang hàng.

Hệ sinh thái Nalix đã phát hành `Nalix.Rbac` và `Nalix.Rbac.Contracts` (`14.4.6`) hỗ trợ Native AOT (`JsonDocument`), làm phẳng kế thừa và kiểm tra vòng lặp, `RbacGrantSet` O(1) không cấp phát trên hot path (hỗ trợ exact, wildcard `prefix.*`, `*`, explicit deny `!node`, `explicitOnly`), và `RbacHierarchyPolicy`.

## Decision

- **D1 — Thêm `Nalix.Rbac` và `Nalix.Rbac.Contracts` (`14.4.6`) cho tầng `server/`.**
  - Khai báo tập trung trong `Directory.Packages.props` và giới hạn trong layer `server` tại `LayerDependencyTests`.

- **D2 — Dùng trực tiếp các kiểu của `Nalix.Rbac`, không bọc adapter.**
  - Dùng trực tiếp `RbacCatalog`, `CompiledRole`, `RbacGrantSet`, `RbacPrincipal`, `RoleAssignment` và `RbacHierarchyPolicy`.
  - Xóa `CompiledRole`, `IRoleCatalog`, `RoleCatalog`, `RoleCatalogCompiler`, `ICommandAuthorization`, `RoleCommandAuthorization`, `IConnectionPrivilegeSink` và `TransportPrivilegeSink`.
  - Giữ `IConnectionRoleTracker` / `ConnectionRoleTracker` và `CommandCaller` cho logic đặc thù của Carbon (Singleplayer `AllowCheats`, `IWorldDoor` theo [ADR-203](ADR-203-friends-on-the-same-network.md), `CARBON_OWNER_ACCOUNTS` và Console).

- **D3 — `resources/config/roles.json` dùng định dạng chuẩn của `Nalix.Rbac`.**
  - Giữ `defaultRole` (`"player"`) và `roles` với `level` tường minh (`USER`, `SUPERVISOR`, `TENANT_ADMINISTRATOR`, `SYSTEM_ADMINISTRATOR`, `OWNER`), `priority`, `inherits`, `permissions`.
  - Bỏ `schemaVersion` và `singleplayerCheatsRole` (chơi đơn bật cheat luôn dùng `"owner"`, `/op` luôn cấp `"admin"`).

- **D4 — Kiểm tra phân cấp bằng `RbacHierarchyPolicy`.**
  - Các lệnh đổi role (`/role`, `/op`, `/deop`) dùng `RbacHierarchyPolicy.CanAssignRole` (chặn cả vượt cấp lẫn leo thang quyền ngang hàng).
  - Các lệnh điều hành (`/mute`, `/unmute`, `/kick`, `/ban`, `/unban`) dùng `RbacHierarchyPolicy.HasStrictPriorityAuthority`.
  - Giữ ngưỡng mặc định `ownerPriority = 255` để giữ nguyên [ADR-137](ADR-137-an-owner-is-never-a-stranger.md) D5: `owner` (`priority = 100`) không thể tự đổi quyền hay phong `owner` cho người khác; chỉ Console vượt cấp tất cả.

## Alternatives considered

- **Giữ `IRoleCatalog` / `ICommandAuthorization` làm lớp bọc quanh `Nalix.Rbac`.** Bỏ: giữ lại các interface và lớp trung gian thừa khi `RbacCatalog` và `CompiledRole` đã đáp ứng trực tiếp.

## Consequences

- `Carbon.Abstractions` tham chiếu `Nalix.Rbac` (và qua đó `Nalix.Rbac.Contracts`), nhưng mọi layer ngoài `server/` (`contracts/`, `engine/`, `graphics/`, `desktop/`) vẫn không tham chiếu `Nalix.Rbac`.
- `roles.json` không còn đọc `schemaVersion` hay `singleplayerCheatsRole`; mỗi role khai báo `level` tường minh.
