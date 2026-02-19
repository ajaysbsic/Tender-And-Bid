# Feature Toggles

## Purpose
Enable safe incremental rollout of features per tenant/use case without redeploying the application.

## Current Implementation
- Service: `IFeatureToggleService` / `FeatureToggleService`
- Persistence: `FeatureFlags` table
- Admin endpoints:
  - `GET /api/admin/feature-flags`
  - `POST /api/admin/feature-flags`

## Toggle Fields
- `FeatureName`
- `IsEnabled`
- `Rollout` (`All`, `Percentage`, `UserList`, `Custom`)
- `RolloutPercentage`
- `AllowedUsers`
- activation/deactivation timestamps

## AI Gate Example
- AI orchestration checks feature enablement before execution (`AIOrchestration` flag).

## Rollout Playbook
1. Create flag in disabled state.
2. Enable for test users/tenant.
3. Increase rollout gradually.
4. Observe logs/metrics.
5. Promote to full rollout.

## Governance
- Restrict write access to Admin role.
- Record all toggle changes to audit logs.
- Use explicit naming convention: `<Module>.<Capability>.<Variant>`.

## Next Enhancements
- Add per-tenant + per-country targeting policies.
- Add flag dependencies and expiry policies.
- Add kill-switch dashboard cards for high-risk features.
