# Observability

## Scope
TABMS observability in Phase 1 covers application logs, audit records, AI decision records, and workflow status updates.

## Components
- Logging:
  - Serilog configured in API host.
  - Structured logs from controllers/services and jobs.
- Audit Service:
  - `IObservabilityService.LogAuditAsync(...)`
  - Stores audit events in `AuditLogs`.
- AI Decision Logging:
  - AI orchestration writes `AIDecisionLogs` with confidence/tokens/model/cost metadata.
- Real-time status:
  - SignalR hub `/hubs/job-status` emits stage updates.
- Background processing:
  - Hangfire dashboard for job monitoring.

## Query APIs
- Admin:
  - `GET /api/admin/audit`
  - `GET /api/admin/ai-decisions`
- Audit module:
  - `GET /api/audit`
  - `GET /api/audit/{id}`

## Operational Guidance
- Track these KPIs:
  - Pipeline stage latency
  - Job success/failure rate
  - AI token usage and per-use-case cost
  - Rule and feature-flag changes by tenant/user
- Keep `take` limits bounded for log query endpoints.

## Next Steps
- Add correlation IDs across request -> job -> event chain.
- Export metrics to Azure Monitor / Application Insights dashboards.
- Add alerting rules for failure spikes and latency thresholds.
