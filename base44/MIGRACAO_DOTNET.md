# Planejamento Consolidado de Migração: JurisVault (`base44`) → .NET (`MelloSilveiraTools`)

Este documento consolida todas as decisões arquiteturais, técnicas e estratégicas (Tópicos 1–7 revisados) para migrar a aplicação **JurisVault** (`D:\Mello Silveira Serviços LTDA\Projetos\base44`, React 18 + Vite + `@base44/sdk` + funções Deno) para o ecossistema **`MelloSilveiraTools`** (`.NET 10`, `VersionPrefix 3.0.1`, PostgreSQL), com independência total da plataforma Base44 e evolução do módulo financeiro para integração bancária real (começando pela **Stone**).

---

## 1. Decisões Estratégicas, Licença e Escopo *(Tópico 1)*

1. **Open Source e Licença:** todo o projeto permanece **open source e gratuito**, mantendo **`GPL-3.0-or-later`** (exigida pelo bundling do ALGLIB em `Optimizations`).
   - *Nota estratégica:* para parceria via SaaS/API com instituições financeiras normalmente não há impedimento; caso uma instituição deseje incorporar módulos em produto fechado proprietário no futuro, será necessário avaliar o efeito *copyleft* da `GPL-3.0-or-later`.
2. **Meta-package `MelloSilveiraTools`:** **`Legal` será incluído** no meta-package `MelloSilveiraTools` quando criado na Fase 3, seguindo o mesmo padrão de configurações/flags opcionais de `AddToolsServices(...)` (como `addMechanicalModels`), sem quebrar consumidores existentes.
3. **Host Único Configurável:** manter **apenas `MelloSilveiraTools.WebApi.Host`**, controlando por `Settings` (padrão `AGENTS.md`: `required` para obrigatórios e nullable `?` para opcionais, sem defaults silenciosos):
   - Contextos/módulos ativos (`Engineering`, `Legal`, `EnableTraining`, futuro `Accounting`).
   - Provedores de autenticação externa (incluindo **`ORCID` exclusivamente quando `Engineering`/pesquisa estiver habilitado**).
4. **Fronteira `Accounting` (Adiada):** não criar pasta nem projeto vazio de `Accounting` na Fase 1. No `base44` atual não existe contabilidade completa (plano de contas, partidas dobradas, DRE, balanço, SPED, NF-e) — apenas gestão financeira jurídica (`FeeAgreement`, `FinancialTransaction`, `TimeEntry`) e a calculadora de índices (`bcbIndices`). Essas estruturas nascem em **`MelloSilveiraTools.Legal.Finance`** para facilitar uma extração futura para `Accounting` sem quebra estrutural.

---

## 2. Estrutura de Pastas em `src/`, `test/` e Solution *(Tópico 2)*

Todos os **12 projetos existentes** preservam `PackageId`, nome do `.csproj`, namespaces e saída centralizada em `build/bin/$(Configuration)/$(MSBuildProjectName)` (`Directory.Build.props`).

### 2.1. Estrutura Alvo

```text
src/
├── MelloSilveiraTools/                              # Meta-package agregador (acima dos contextos)
│
├── Common/                                          # Infraestrutura transversal (sem regra de domínio)
│   ├── MelloSilveiraTools.Core/
│   ├── MelloSilveiraTools.Database/
│   ├── MelloSilveiraTools.Database.Migrator/        # Novos MigrationContext: Legal (e futuro Accounting)
│   ├── MelloSilveiraTools.WebApi/
│   └── MelloSilveiraTools.Plugins/
│
├── Hosts/                                           # Executáveis, UIs e bootstrapper (IsPackable=false)
│   ├── MelloSilveiraTools.WebApi.Host/              # Host único configurável (API + UIs estáticas)
│   ├── MelloSilveiraTools.WebUi/                    # Blazor WASM (Engenharia -> /engineering)
│   ├── MelloSilveiraTools.Legal.WebUi/              # React 18 + Vite (JurisVault -> /legal) [Fase 5]
│   └── MelloSilveiraTools.Launcher/
│
├── Engineering/                                     # Contexto atual: Engenharia de Materiais / Biomecânica
│   ├── MelloSilveiraTools.Mathematics/
│   ├── MelloSilveiraTools.MechanicsOfMaterials/
│   └── MelloSilveiraTools.MechanicsOfMaterials.Optimizations/
│
└── Legal/                                           # Contexto Jurídico (criado na Fase 3 — 2 pacotes)
    ├── MelloSilveiraTools.Legal/                    # Entidades, filtros, regras, commands, validators, endpoints
    │                                                #   (inclui subnamespaces *.Legal.Finance e *.Legal.Training)
    └── MelloSilveiraTools.Legal.Integrations/       # DataJud, DJEN, BrasilAPI, BCB, IA, IBankProvider/IPaymentProvider,
                                                     #   Stone/Pagar.me, OFX e BackgroundServices

# Futuro (apenas quando houver escopo contábil real):
# src/Accounting/

test/
├── UnitTests/                                       # Subpastas: Common/, Engineering/, Legal/
└── AcceptanceTests/                                 # Subpastas: Common/, Engineering/, Legal/
```

### 2.2. Arquivos Afetados na Movimentação (Fase 1)
1. `MelloSilveiraTools.sln` (novas Solution Folders `Common`, `Hosts`, `Engineering` dentro de `src`, `NestedProjects` e caminhos dos `.csproj`, mantendo `MelloSilveiraTools` na raiz de `src`).
2. Todos os `.csproj` com `<ProjectReference>` em `src/` e `test/` (`UnitTests.csproj`, `AcceptanceTests.csproj`).
3. CI/CD e Docker:
   - `.github/workflows/publish_launcher_executables.yml`
   - `.github/workflows/publish_nuget_package.yml`
   - `.github/workflows/release_candidate.yml`
   - `docker-compose.yml`
   - `Dockerfile`s em `MelloSilveiraTools.Database.Migrator` e `MelloSilveiraTools.WebApi.Host`
4. Documentação e cobertura: `AGENTS.md`, `README.md` e revisão de `coverlet.runsettings` se novos projetos forem adicionados.

---

## 3. Comparativo: `base44` vs. Estado Atual de `Tools` (`v3.0.1`)

- **Inventário `base44`:** SPA React 18 (32+ páginas em `src/pages/` + `src/pages/training/`, 49 componentes Radix/shadcn em `src/components/ui/`), 30 entidades `.jsonc`, 6 funções Deno (`aiGateway`, `bcbIndices`, `brasilApiLookup`, `datajudQuery`, `djenSync`, `setUserAccess`).

| Camada | Já existe em `MelloSilveiraTools` | Gap a construir |
| --- | --- | --- |
| **Core / Resiliência / Cache / E-mail** | `Result<T>`, `CommandBase`/`IValidator`, Polly v8, caches L1/L2, `IEncryptionService`, `IEmailService`, `ICurrentUserProvider`, `TimeProvider`, Serilog. | Pipelines Polly dedicados às integrações externas (`DataJud`, `DJEN`, `BrasilAPI`, `BCB`, `IA`, `Stone`/`Pagar.me`). |
| **Storage de Arquivos** | `IFileStorageService` (`Local`, `AWS S3`, `Azure Blob`, `DFS`), `FileStorageHealthCheck`, `MapStorageEntryMetadataEndpoints`. | URLs pré-assinadas por tenant/documento privado para o Portal do Cliente. |
| **Persistência & Migrations** | `IRepository`/`PostgresRepository` (Npgsql puro, AOT-clean, `NpgsqlBatch`, `[Filter]`, cache SQL) + `Database.Migrator` (DbUp com `MigrationContext`). | Multi-tenant (`companies`, `company_memberships`, `app.current_company_id`), schema/entidades `Legal` + `MigrationContext.Legal`. |
| **API REST / Web** | `app.MapCrud<TEntity, TFilter>(...)`, `CrudController`, `ExceptionHandlingHttpMiddleware`, Swagger Bearer, CORS, Rate Limiting, Health Checks, NDJSON. | Endpoints `/api/v1/legal/...`, regras financeiras transacionais, webhooks (`202 Accepted`) e conciliação. |
| **Auth / MFA / RBAC** | `AddJweAuthentication`, `MapAuthEndpoints` (Register/Login/Refresh/Validate), `UserContextMiddleware`, `SuperuserOnly`. | `password_hash` *nullable*, `email`/`email_verified`, `user_external_logins`, OAuth/OIDC (Google, Outlook, Apple, LinkedIn, ORCID), TOTP/MFA (`require_mfa`), reset de senha, RBAC por tenant (`UserAccessLevel`). |
| **Auditoria** | Serilog PostgreSQL sink (`Logger__Database`). | Tabela `audit_logs` de domínio consultável pela UI por empresa/entidade/usuário. |
| **Jobs Recorrentes** | `IHostedService` apenas para seeding. | `BackgroundService` + `PeriodicTimer` para `djenSync`, processamento de `webhook_events` e polling bancário de fallback. |

---

## 4. Autenticação, MFA, Multi-Tenant e RBAC *(Tópico 3 — Fase 2)*

### 4.1. Schema (`Scripts/Common/0003_add_external_auth_and_tenancy.sql`)
Evolução sobre `0001_create_users.sql` (onde `password_hash` hoje é `NOT NULL` e não há e-mail nem tenancy):
- **`users`:** tornar `password_hash` *nullable*; adicionar `email TEXT NULL`, `email_verified BOOLEAN NOT NULL DEFAULT FALSE` e `status TEXT NOT NULL` (`pending_verification`, `pending_approval`, `active`, `suspended`) — evitando misturar contas aguardando verificação/aprovação com contas bloqueadas.
- **`companies`:** tenant PJ com `id`, `name`, `document`, `is_active`, **`require_mfa BOOLEAN NOT NULL DEFAULT FALSE`**.
- **`company_memberships` (N:M):** `id`, `company_id` FK → `companies`, `user_id` FK → `users`, `role TEXT` / `access_level`, `status TEXT` (`pending_approval`, `active`, `suspended`), `is_active BOOLEAN`, `UNIQUE (company_id, user_id)`. Permite que um mesmo usuário (advogado autônomo, consultor ou futuro contador) atue em múltiplos escritórios PJ.
- **`user_external_logins`:** `id`, `user_id` FK → `users`, `provider TEXT`, `provider_subject_id TEXT`, `provider_email TEXT NULL`, `creation_timestamp TIMESTAMPTZ`, `UNIQUE (provider, provider_subject_id)`.
- **`user_action_tokens`:** tabela unificada para segurança e LGPD (`id`, `user_id` FK → `users`, `token_hash TEXT` SHA-256, `purpose TEXT` ∈ `password_reset`, `email_verification`, `company_invite`, `external_link_confirmation`, `expires_at TIMESTAMPTZ`, `consumed_at TIMESTAMPTZ NULL`, `creation_timestamp TIMESTAMPTZ`). Garante uso único, TTL curto e zero exposição de tokens em claro.
- **`user_mfa_settings` / códigos de recuperação:** segredo TOTP e códigos de backup criptografados via `IEncryptionService`.
- **`audit_logs`:** trilha de auditoria de domínio (empresa, usuário, ação, entidade, `entity_id`, metadados JSON em `TEXT`, `creation_timestamp`).
- **RLS *single round-trip* e `ClientPortal`:** `PostgresRepository` passa a setar `app.current_user_id` **e** `app.current_company_id` no mesmo `NpgsqlBatch` (com funções auxiliares `SECURITY DEFINER` validando associação ativa em `company_memberships`). Para o papel **`cliente`** (`ClientPortal`), exigir vínculo explícito (`clients.user_id` / `client_portal_access`) para restringir o RLS **exclusivamente** aos próprios processos, documentos e cobranças.

### 4.2. Provedores (`IExternalAuthProvider`) e Regras de Segurança
- Fluxo **OAuth 2.0 / OIDC com PKCE + `state`** no backend; implementação leve e AOT-clean (`HttpClient` tipado + Polly v8 + `Microsoft.IdentityModel.JsonWebTokens`).
- Após autenticação externa, o `Tools` emite seu **próprio JWE** (access/refresh) via `IAuthenticationTokenService`.
- **Nunca auto-vincular por e-mail:** se um login externo retornar e-mail já cadastrado, recusar o *auto-merge* e exigir login na conta existente (ou confirmação explícita por e-mail) para associar o provedor.

| Provedor | Detalhes Técnicos | Contexto | Regras Específicas |
| --- | --- | --- | --- |
| **Google** | OIDC / OAuth 2.0 | Todos | Validar `sub` e `email_verified`. |
| **Outlook (Microsoft)** | Microsoft Identity Platform v2.0 (`common/v2.0` ou `consumers`) | Todos | Usar `oid` + `tid` (ou `sub` por app) como `provider_subject_id`. |
| **Apple** | Sign in with Apple (OIDC, `response_mode=form_post`) | Todos | Requer Apple Developer Program (\$99/ano). `email` (muitas vezes `@privaterelay.appleid.com`) só vem na **1ª autorização** — persistir `sub` imediatamente. `client_secret` JWT **ES256** (chave `.p8`, máx. 6 meses) gerado dinamicamente com `TimeProvider`. |
| **LinkedIn** | OIDC (`openid`, `profile`, `email`) | Todos | Usar *"Sign In with LinkedIn using OpenID Connect"* (`/userinfo`); exige LinkedIn Page verificada. |
| **ORCID** | OAuth 2.0 / OIDC (`orcid.org` / `sandbox.orcid.org`) | **Exclusivo `Engineering` (Pesquisa)** | **Apenas vínculo secundário** em conta já autenticada (elimina contas órfãs sem e-mail). Depois de vinculado, permite login via ORCID. |
| **TOTP / MFA** | RFC 6238 + códigos de recuperação | Todos | *Opt-in* individual + obrigatoriedade por empresa via `companies.require_mfa`. |

---

## 5. Modelagem de Dados e Domínio `Legal` *(Tópico 4 — Fase 3)*

1. **Tipos nativos PostgreSQL:**
   - `TEXT` apenas para strings e payloads JSON opacos.
   - **`NUMERIC(18,2)`** para valores monetários (nunca `double`/`float`).
   - **`DATE`** / **`TIMESTAMPTZ`** para prazos, vencimentos e timestamps.
   - **`BOOLEAN`** para flags.
   - **`BIGSERIAL` / `BIGINT`** como PK/FK (padrão `EntityBase`). *Não há dados reais no Base44 (apenas dados de teste), portanto não é necessário `legacy_id` nem utilitário de importação JSON/CSV.*
2. **Escopo completo (30 entidades):**
   - **24 entidades operacionais** (`LegalCase`, `CaseMovement`, `CaseTask`, `CaseComment`, `LegalDeadline`, `CourtHoliday`, `OfficialPublication`, `MonitoredOab`, `Client`, `LegalLead`, `ContractDocument`, `Document`, `DocumentComment`, `DocumentRequest`, `DocumentTemplate`, `FeeAgreement`, `FinancialTransaction`, `TimeEntry`, `UserAccessLevel`, `AiProviderConfig`, `IntegrationSetting`, além de `Company`, `User`, `AuditLog` no `Common`).
   - **6 entidades de Treino/Simulados** (`ExamContest`, `Question`, `QuestionOption`, `QuestionAnswer`, `StudyTrail`, `UserProgress`): **migradas já na Fase 3**, isoladas em `MelloSilveiraTools.Legal.Training` e controladas pela flag **`EnableTraining`**.
3. **Normalização:** substituir campos denormalizados do `base44` (`client_name`, `case_title`, `created_by_name`) por **FKs reais + `JOIN`/DTO** no PostgreSQL.
4. **Exclusão (*Soft Delete*):** colunas `is_deleted BOOLEAN NOT NULL DEFAULT FALSE` + `deleted_at TIMESTAMPTZ NULL` nas entidades jurídicas e financeiras críticas (`Client`, `LegalCase`, `FeeAgreement`, `FinancialTransaction`, `TimeEntry`, `Document`, `ContractDocument`, etc.); *hard delete* apenas em rascunhos/tabelas auxiliares.

---

## 6. Backend, Funções Deno e Regras Financeiras *(Tópico 5 — Fase 4)*

### 6.1. Padrões de Serviço e Rotas
- **Convenção de rotas REST:** prefixo por contexto — **`/api/v1/legal/...`** e **`/api/v1/engineering/...`**, mantendo **`/api/v1/auth`**, **`/api/v1/storage-entry-metadata`**, **`/api/v1/plugins`** e **`/api/health`** globais.
- **Jobs recorrentes (`djenSync`, processamento de `webhook_events`, polling bancário):** **`BackgroundService` + `PeriodicTimer` nativo** (zero dependência pesada, AOT-clean) com controle de última execução/cursor no PostgreSQL.
- **`aiGateway` (credenciais de IA):** **BYOK por empresa** (chaves criptografadas via `IEncryptionService` em `AiProviderConfig`), com **fallback opcional** para chave global do host configurada em `Settings`.
- **Demais funções portadas com `HttpClient` tipado + Polly v8:** `bcbIndices` (SGS: IPCA 433, IGP-M 189, Selic 11, CDI 12), `brasilApiLookup`, `datajudQuery`, `djenSync`, `setUserAccess`.

### 6.2. Correções Obrigatórias no Módulo Financeiro (`MelloSilveiraTools.Legal.Finance`)
No `base44` atual, a lógica financeira roda no frontend (`finance.js` / `financeActions.js`) sem atomicidade, com `list(..., 500)` em memória e com bug em `billTimeEntries` (soma horas de clientes diferentes e atribui tudo ao `first?.client_id`). Na migração `.NET`:
1. **Atomicidade transacional:** criação de contrato + parcelas (`buildInstallments`), baixa + upload/registro de comprovante + `audit_logs`, reembolso de custa (`+30d`) e faturamento de horas executam em **transações únicas** no PostgreSQL.
2. **Agregação e paginação em SQL:** KPIs, filtros combinados, atrasos (`effectiveStatus`) e exportação CSV gerados no backend via `FilterBase` e queries agregadas.
3. **Regra definitiva de `billTimeEntries`:**
   - Nova FK **`time_entries.financial_transaction_id BIGINT NULL REFERENCES financial_transactions(id)`** (rastreabilidade completa entre fatura e cada apontamento/processo).
   - **Nunca** mistura clientes diferentes (sempre gera ao menos 1 `FinancialTransaction` por `client_id` na mesma transação SQL).
   - Parâmetro **`group_by_case`** (padrão `true`):
     - `true`: gera 1 fatura por `(client_id, case_id)`, mantendo `case_id` preenchido na transação.
     - `false`: agrupa vários processos **do mesmo cliente** em 1 única fatura (`case_id = NULL`), preservando a origem exata de cada hora via `time_entries.financial_transaction_id`.

---

## 7. Frontend React e Convivência com Blazor `WebUi` *(Tópico 6 — Fase 5)*

1. **Monorepo:** trazer o código React de `D:\Mello Silveira Serviços LTDA\Projetos\base44` para **`src/Hosts/MelloSilveiraTools.Legal.WebUi/`** (mantendo os 49 componentes Radix/shadcn em `src/components/ui/`).
2. **Independência total do Base44 no Dia 1 da Fase 5:**
   - Assim que o OpenAPI da Fase 4 existir, remover imediatamente **`@base44/sdk`** e **`@base44/vite-plugin`** do `package.json` (zero chamadas, builds ou pacotes ligados à Base44).
   - Reescrever as chamadas diretamente para um **cliente `fetch` / OpenAPI fortemente tipado** apontando para `/api/v1/legal/...` e `/api/v1/auth/...`.
3. **Hospedagem de menor custo e mesma origem:**
   - **Host único (`WebApi.Host`) servindo ambos os frontends estáticos:** Blazor WASM em **`/engineering`** e React em **`/legal`** (`wwwroot/engineering` e `wwwroot/legal`).
   - **Build Docker/CI:** o `Dockerfile` de `WebApi.Host` ganhará um estágio **`node:22-alpine`** (`npm ci && npm run build`) para copiar `dist/` em `wwwroot/legal`, mantendo o `dotnet build MelloSilveiraTools.sln` local **desacoplado** de Node.
   - Benefícios: **1 único container de app** (menor RAM/CPU em nuvem/VPS), *same-origin* (sem CORS complexo e compatível com cookies `HttpOnly; SameSite=Strict` se adotados).
   - **Parametrização obrigatória desde o Dia 1** (garante migração trivial para CDN estática / containers Nginx separados se o time crescer):
     - React: `VITE_BASE_PATH` (default `/legal/`) no `vite.config.js` e React Router `basename`; `VITE_API_BASE_URL` (default `""` = mesma origem) no cliente HTTP.
     - Blazor: `<base href>` parametrizável no build.
     - API: `AllowedCorsOrigins` parametrizável em `Settings` + suporte a Bearer JWE.

---

## 8. Conciliação Bancária Real e Estratégia Stone *(Tópico 7 — Fase 6)*

Princípio: **"Núcleo Agnóstico, Stone Primeiro"** — interfaces **`IBankProvider`** e **`IPaymentProvider`** declaradas em **`MelloSilveiraTools.Legal.Integrations`** (promovidas para `Common` apenas se um segundo domínio passar a usá-las).

### 8.1. Modelo de Dados (*Previsto* vs. *Realizado*)
- **`bank_accounts`:** conta lógica da empresa (`company_id`, instituição, provedor, identificador, saldo sincronizado, cursor/última data de sync).
- **`bank_connections`:** credenciais/tokens/referência de certificado **criptografados** via `IEncryptionService` (nunca em texto puro nem no Git).
- **`bank_transactions`:** extrato bruto **imutável (*append-only*)**, com `UNIQUE (bank_account_id, external_transaction_id)` para **idempotência**.
- **`financial_reconciliations` (N:M):** `bank_transaction_id`, `financial_transaction_id`, **`allocated_amount NUMERIC(18,2)`**, **`adjustment_amount NUMERIC(18,2)`**, **`adjustment_reason`** (`juros_multa`, `tarifa_bancaria`, `desconto`, `pagamento_parcial`), `match_type` (`auto`/`manual`), `reconciled_by_user_id`, `reconciled_at`. Garante fechamento exato ao centavo.
- **`webhook_events` (*Inbox* idempotente):** `UNIQUE (provider, external_event_id)`, payload bruto `TEXT`, `status` (`pending`/`processed`/`failed`), `attempts`, `received_at`, `processed_at`.

### 8.2. Webhooks, Conciliação e Conectores
- **Fluxo de Webhooks (*Inbox Pattern*):**
  1. Endpoint valida assinatura, grava em `webhook_events` e retorna **`202 Accepted`** (com **override configurável por provedor para `200 OK`**, caso a homologação da Stone exija igualdade estrita com `200`, pois a documentação pública cita `200`).
  2. `BackgroundService` processa `webhook_events` de forma assíncrona, atualiza `bank_transactions` e executa a conciliação; polling periódico atua como fallback de segurança.
- **Conciliação Híbrida:**
  - **Baixa automática:** apenas quando houver `external_charge_id` exato originado pelo sistema (ex.: cobrança Pagar.me).
  - **Sugestão 1-clique:** quando vier de extrato/OFX sem ID de cobrança (match por valor, janela de data e CPF/CNPJ).
- **Ordem dos Conectores:**
  1. **`OFX` (MVP gratuito):** importação de extrato `.ofx` de qualquer banco brasileiro para validar a conciliação.
  2. **`Stone` (primeiro conector oficial):**
     - *Stone Partner Program* (*Partner Hub*): acesso a *sandbox*, suporte técnico e selos (*Official → Prime*).
     - *Stone Banking / OpenBank API + Webhooks:* saldo, extrato (internas, TED/DOC, Pix, bloqueios) e eventos em tempo real.
     - *API Pagar.me V5:* emissão de cobrança vinculada aos contratos (`fixo_parcelado` → boleto/PIX/cartão; `partido_mensal` → assinaturas/recorrências) com baixa automática via webhook.
  3. **`OpenFinance` (futuro / opcional):** adaptador para agregador (ex.: Pluggy, Belvo, Klavi, Tecnospeed) em modo *BYOK*. Não virar participante direto do Open Finance Brasil (custo/carga regulatória desproporcionais).
- **Posicionamento Comercial (Pitch Stone):** focar em **aquisição/retenção de Contas PJ no vertical jurídico** e **TPV/recorrência** (contrato → cobrança Pagar.me → webhook → conciliação no processo). A compatibilidade multibanco entra como facilitador de migração.
- **Escopo seguro na v1:** apenas **leitura (saldo/extrato) + emissão de cobrança + conciliação**. Deixar iniciação de transferências/pagamentos de saída fora da v1.

---

## 9. Roadmap Consolidado (Fases 1 a 6)

1. **Fase 1 — Reorganização Estrutural:** mover os 12 projetos existentes (`MelloSilveiraTools` na raiz de `src/`, demais em `Common/`, `Engineering/`, `Hosts/`), atualizar `.sln`, `.csproj`, Docker, workflows, `AGENTS.md` e `README.md`, validar `dotnet build` e `dotnet test`.
2. **Fase 2 — Extensões no `Common`:** `companies`, `company_memberships`, `user_external_logins`, `user_action_tokens`, `user_mfa_settings`, `audit_logs`, `password_hash` *nullable*, status explícito (`pending_verification`/`pending_approval`/`active`/`suspended`), RLS multi-tenant + isolamento `ClientPortal`, **Google**, **Outlook**, **Apple**, **LinkedIn**, **ORCID (vínculo secundário exclusivo `Engineering`)**, **TOTP/MFA** (`require_mfa`) e RBAC granular.
3. **Fase 3 — Migração do Banco (`Legal`):** criar `src/Legal/MelloSilveiraTools.Legal` e `MelloSilveiraTools.Legal.Integrations` (incluídos no meta-package com configurações opcionais), `MigrationContext.Legal`, converter as 30 entidades (com `EnableTraining` e subnamespace `*.Legal.Finance`) usando tipos nativos, normalização e *soft delete* (sem `legacy_id` nem importador Base44).
4. **Fase 4 — Serviços, Integrações e Endpoints (`Legal`):** portar as 6 funções Deno (`HttpClient` + Polly v8 + `BackgroundService`/`PeriodicTimer`), `aiGateway` *BYOK* criptografado, corrigir atomicidade/agregação SQL e `billTimeEntries` (`financial_transaction_id` + `group_by_case`), expor `/api/v1/legal/...`.
5. **Fase 5 — Frontend React:** mover para `src/Hosts/MelloSilveiraTools.Legal.WebUi/`, remover `@base44/sdk` e `@base44/vite-plugin` no Dia 1 da Fase 5, reescrever para cliente `fetch`/OpenAPI tipado, adicionar estágio `node:22-alpine` no `Dockerfile` do `WebApi.Host` (mantendo `dotnet build` local sem Node), servir `/engineering` e `/legal` no host único parametrizado por env, atualizar `docker-compose.yml` e testes Testcontainers.
6. **Fase 6 — Conciliação Bancária & PoC Stone:** criar `bank_accounts`, `bank_connections`, `bank_transactions`, `financial_reconciliations` (com `adjustment_amount`/`adjustment_reason`), `webhook_events` (`202 Accepted` / override `200`), conector **OFX**, depois **Stone Banking + Pagar.me V5** em *sandbox* (e futuro **Open Finance *BYOK***).

---

## 10. Status de Execução (Fases 1–6 Concluídas) & Planejamento Futuro Auditado

As **Fases 1 a 6** descritas neste documento — mais os micro-ajustes finais e a eliminação de todos os warnings de segurança `NU1903` — foram implementadas, validadas (incluindo **895/895** testes unitários `Common`+`Legal`, **4/4** testes `[PostgresIntegrationFact]` em PostgreSQL real via Docker e `npm run build` limpo em `MelloSilveiraTools.Legal.WebUi`) e commitadas na branch `feature/jurisvault-dotnet-migration`:

| Bloco | Commit | Escopo |
| :--- | :--- | :--- |
| Fase 1 | `d7da5de` | Reorganização em `src/Common/`, `src/Engineering/`, `src/Hosts/` e `test/*/{Common,Engineering}`. |
| Fase 2 | `e722fb6` | Multi-tenant, OAuth/OIDC, TOTP MFA, Action Tokens SHA-256, RBAC e `FORCE RLS` *single round-trip*. |
| Fase 3 | `c61d0e5` | `MelloSilveiraTools.Legal` / `Legal.Integrations`, `MigrationContext.Legal`, 27 entidades e `ClientPortal` RLS. |
| Fase 4A | `726c6d2` | Padronização `/api/v1/engineering/...` e gate `EnableEngineering`. |
| Fase 4B+4C | `8612449` | Porte das 6 funções Deno, motor financeiro transacional, URLs assinadas e APIs `/api/v1/legal/...`. |
| Fase 5A | `fa290aa` | Coexistência `/engineering/` (Blazor) + `/legal/` (React) e estágio `node:22-alpine` no `Dockerfile`. |
| Fase 5B | `ddc0353` | Migração React 18 em `MelloSilveiraTools.Legal.WebUi` (`0` referências `@base44`). |
| Fase 6 | `036af99` | OFX 1.x/2.x, Stone Banking, Pagar.me V5, Webhook Inbox (`202`/`200`), conciliação híbrida e aba `"Conciliação & Cobranças"`. |
| Ajustes finais | `119be0a` | Role default `'advogado'`, logout via `useAuth()`, 41 tabelas no `Launcher` e update *in-place* de `ai-configs/{id}`. |
| Segurança NuGet | `43a8791` | Upgrade `10.0.16` / `8.25.0` — `0` pacotes vulneráveis e `0` warnings `NU1903` em 16/16 projetos. |

### Próximos Passos Auditados
O planejamento detalhado pós-Fase 6 — incluindo **Fase E.0** (correções críticas detectadas na auditoria), **Fase E** (extração do módulo financeiro apartado `src/Finance/` + `legal_finance_links` + `RunGroupOrder` no DbUp), **Fase A/B** (Go-Live Stone OpenBank + Pagar.me V5), **Fase F** (`src/Accounting/` + retenções IRRF/CSRF/ISS/Simples + NFS-e), **Fase C** (`IPayoutProvider` com FIDO2/WebAuthn ou OCRA + *Maker-Checker*) e **Fase D** (Banco Inter PJ, Cora PJ e Open Finance BYOK) — está consolidado em [`stone-banking-roadmap.md`](../.agents/prompts/feature-planning/stone-banking-roadmap.md).

A cópia canônica deste planejamento, o registro de progresso e o relatório completo da auditoria pós-migração (4 ondas) também estão centralizados em `.agents/prompts/feature-planning/`:
- [`jurisvault-dotnet-migration-plan.md`](../.agents/prompts/feature-planning/jurisvault-dotnet-migration-plan.md)
- [`jurisvault-dotnet-migration-progress.md`](../.agents/prompts/feature-planning/jurisvault-dotnet-migration-progress.md)
- [`jurisvault-post-migration-audit-and-optimizations.md`](../.agents/prompts/feature-planning/jurisvault-post-migration-audit-and-optimizations.md)
