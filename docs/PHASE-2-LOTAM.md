# Phase 2 LOTAM Strategy

## Goal
Add country-specific behavior (starting with LOTAM) without destabilizing core workflow logic.

## Architectural Approach
Use an Abstract Factory style for regional packs:
- Compliance policy provider
- Pricing strategy provider
- Risk scoring profile provider
- Standards mapping provider

Each country/region package supplies concrete implementations and metadata.

## Planned Interfaces
- `IComplianceStrategy`
- `IPricingStrategy`
- `IRiskScoringStrategy`
- `IStandardsResolver`
- `IRegionModuleFactory`

## Runtime Resolution
- Resolve region by tender metadata (`countryCode`, industry, tenant policy).
- Route to region factory.
- Fallback to default global strategy when pack is unavailable.

## Data and Configuration
- Region-aware rules in `RuleDefinitions` and flags in `FeatureFlags`.
- Region-specific prompt versions in prompt templates/versions.
- Standards mapping by region and domain.

## Rollout Plan
1. Enable LOTAM pack behind feature flags.
2. Pilot with selected tenants/countries.
3. Compare outcomes vs global baseline.
4. Expand by country once KPIs stabilize.

## KPIs
- Decision confidence drift by country.
- Compliance false-positive/false-negative rates.
- Margin quality and win-probability calibration.
