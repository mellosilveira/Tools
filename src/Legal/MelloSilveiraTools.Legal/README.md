# MelloSilveiraTools.Legal

Native AOT-compatible (`IsAotCompatible=true`) legal domain package containing PostgreSQL entities, `FilterBase` query filters, normalized `JOIN` read DTOs, settings, and DI registration for multi-tenant law office management, legal finance, and optional exam training.

## Namespaces

- `MelloSilveiraTools.Legal.Entities` / `Filters` / `Models` — CRM, cases, movements, tasks, comments, deadlines, court holidays, monitored OABs, DJEN publications, document templates/vault/contracts/comments/requests, access levels, AI provider configs, and integration settings (18 entities).
- `MelloSilveiraTools.Legal.Finance.Entities` / `Filters` / `Models` — Fee agreements, financial transactions, and timesheet entries (3 entities).
- `MelloSilveiraTools.Legal.Training.Entities` / `Filters` / `Models` — Exam contests, questions, options, answers, study trails, and user progress (6 entities).

## Registration

```csharp
services.AddLegalServices(new LegalSettings { EnableTraining = true });
```

## Notes

- Total: **27 entities** mapped 1:1 to `Database.Migrator/Scripts/Legal/0001..0004`, with grants, `SECURITY DEFINER` ClientPortal helpers, and forced multi-tenant RLS policies defined in `0005_enable_legal_rls_policies.sql`.
- Tables whose SQL `company_id` column is nullable (`court_holidays`, `exam_contests`, `questions`, `question_options`, `question_answers`, `study_trails`) inherit `EntityBase` with `long? CompanyId` so global/shared rows persist as SQL `NULL` without `CompanyScopedEntityBase` enforcement overriding them.
