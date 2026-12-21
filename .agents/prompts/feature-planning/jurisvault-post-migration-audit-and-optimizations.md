# Auditoria Completa Pós-Migração & Plano de Otimizações

> [!NOTE]
> Revisão consolidada **100% read-only** na branch `feature/jurisvault-dotnet-migration` (`HEAD` = `62e9ed2`), conduzida por 5 auditores especialistas: `.NET` (`dotnet-audit-specialist`), `DBA/PostgreSQL` (`dba-audit-specialist`), `Frontend` (`frontend-audit-specialist`), `Product Manager` (`specialist-product-manager`) e `QA/CI` (`qa-audit-specialist`).
> Nenhum arquivo do repositório (`src/`, `test/`, `base44/`) foi alterado. Os achados bancários pré-existentes da **Fase E.0** permanecem centralizados em [stone-banking-roadmap.md](./stone-banking-roadmap.md) e não são duplicados aqui.

## Resumo Executivo

| Dimensão | Principais Números & Riscos |
| :--- | :--- |
| **Bugs críticos de contrato/fluxo** | 8 quebras sistêmicas UI ↔ API ↔ SQL (`_stateCache` Scoped, roles divergentes, Portal do Cliente, upload/download, `created_date`, `/companies/members`, `.filter({ id })`, `AiSettings`) |
| **Brechas críticas de segurança/RLS** | `X-Forwarded-For` spoofing, `/mfa/setup` sem step-up, SSRF em `CustomBaseUrl`, `process-inbox` global sem `SuperuserOnly`, `estudante`/`admin_estudos` com acesso pleno ao domínio jurídico, `search_path` sem `pg_temp` em 16 funções `SECURITY DEFINER`, zero FKs compostas `(company_id, id)` |
| **Otimizações de recursos** | **`-40–60%`** JS inicial (`React.lazy`), **`-85–95%`** payload em Dashboard/Financeiro/RelatoriosBI (7.800+ linhas → endpoints SQL existentes), **`3 → 1`** round-trip/req no `UserContextMiddleware`, fim do fan-out per-row em RLS, Dockerfile multi-stage enxuto e não-root |
| **Redução de código (LOC)** | **`~1.950–2.500 LOC`** elimináveis (`.NET`: ~550–620; `Frontend`: ~800–1.100; `Testes`: ~600 + **3–4×** mais rápido com Docker) |
| **Gaps de QA & CI** | 0 testes HTTP de integração para os 12 grupos de endpoints das Fases 2/4/5/6; CI não dispara nem valida `Legal.WebUi` ou `docker build` |

---

## 1. Bugs Críticos & Inconsistências de Contrato (UI ↔ API ↔ SQL)

### 1.1 Autenticação OAuth & Sessão
- **Quebra total de OAuth real em produção (CRITICAL — `.NET`):** `ExternalAuthService` é registrado como `Scoped` (`WebApi/DependencyInjection.cs:190`), mas guarda `_stateCache` em `ConcurrentDictionary` de instância (`ExternalAuthService.cs:96,185-215`). O `state` gerado no `/start` é perdido no `/callback`.
  - *Correção:* mover para cache `Singleton` com TTL limitado (`ISingleLevelCache` ou `IDistributedCache`).
- **Fluxo OAuth/MFA quebrado no frontend (HIGH — `Frontend`/`PM`):**
  - `OAuthCallback.jsx:15-51` ignora `?error=`, nunca limpa `sessionStorage`, não valida `state` e não trata `409 external_link_confirmation_required`.
  - `Mfa.jsx:78` + `authMfaFlow.js:69-76` geram `redirectUri` incorreto (`/legal/` em vez de `/legal/oauth/callback/${provider}`).
  - `MfaManage.jsx:46` lê `status.methods.includes(id)`, `MfaMethodSetup.jsx:129,136,139` lê `secret_formatted`/`qr_code`, `MfaFlow.jsx:18` checa `mfa_management_token` inexistente, strings em inglês e métodos SMS ausentes no backend.
  - `MfaEndpoints.cs:51` documenta disable por recovery code no XML doc, mas o código não implementa.
- **`HttpClient` capturado por Singletons (HIGH — `.NET`):** provedores OAuth `Singleton` capturam `HttpClient` uma única vez de `IHttpClientFactory` (`WebApi/DependencyInjection.cs:189,215-254`), causando DNS staleness.

### 1.2 Desalinhamento Sistêmico de Roles & RBAC
- **UI usa nomes legados do Base44 (CRITICAL — `Frontend`/`PM`):** a interface verifica `admin_profissional`, `gerente`, `profissional`, `leitura_profissional` e `convidado` em `useAccessControl.js:6-12,34-42`, `AppLayout.jsx:10` (`CLIENT_PORTAL_ROLE = 'convidado'`), `RoleManagement.jsx:19-28,98`, `authApi.js:31,227`, `AiSettings.jsx:16`, `Settings.jsx:107` e `ReconciliationPanel.jsx:132` (bloqueando inclusive `socio` e `financeiro`).
- **`/companies/members` retorna membership bruto (CRITICAL — `Frontend`/`PM`):** `CompaniesEndpoints.cs:358-380` devolve `CompanyMembershipEntity` sem `fullName`/`email`, gerando `TypeError` em `RoleManagement.jsx:176,196,255` e `AccessManagement.jsx:221`. Além disso:
  - `RoleManagement.jsx:66,103` e `AccessManagement.jsx:130` enviam `membership.id` como `user_id` para `setUserAccess`.
  - `Settings.jsx:41` envia `user.id` em vez de `membershipId` para `User.delete`.

### 1.3 Portal do Cliente Inoperante
- **Contrato de `/auth/me` incompleto (CRITICAL — `Frontend`/`PM`):** `CurrentUserInfo` (`AuthEndpoints.cs:103-115`) omite `linkedClientId`, `linkedClientName`, `allowedLevels` e `canAccessStudy`.
- **403 e campo errado no hook de acesso (CRITICAL — `Frontend`/`PM`):** `useAccessControl.js:20-24` chama `/access-levels` (`CompanyStaff`, retornando `403`) e lê `access_levels` em vez de fazer parse de `accessLevelsJson`.
- **Divergência `visible_to_client` vs `visible_in_portal` (CRITICAL — `Frontend`/`PM`):** `ClientPortal.jsx:22,28,34,40`, `DocumentForm.jsx:63,252`, `LegalCaseForm.jsx:43,243` e `PortalPendingRequests.jsx:44` usam `visible_to_client`, enquanto o backend/SQL usa `visible_in_portal`.
- **Filtro e convite incompatíveis:** `CaseMovementFilter.cs` não expõe `ClientId`; `InviteClientDialog.jsx:29-47` usa `'convidado'` e `User.filter({ email })`.

### 1.4 Documentos & Storage (404 Garantido)
- **URL invertida (CRITICAL — `Frontend`/`PM`):** `entityClient.js:242` chama `/api/v1/storage-entry-metadata/download/${storageId}`, mas o backend expõe `GET /{fileId:long}/download` (`StorageEntryMetadataEndpoints.cs:124`).
- **Upload descarta `storage_entry_id` e URL assinada omite `document_id` (CRITICAL — `Frontend`/`PM`):** `DocumentForm.jsx:112-113`, `PortalPendingRequests.jsx:31-41`, `DocumentDetail.jsx:62` e `PortalDocuments.jsx:23`.
- **Chave de assinatura volátil (HIGH — `.NET`):** `Legal/DependencyInjection.cs:39-40` e `DocumentDownloadTokenService.cs:58-59` fazem fallback silencioso para chave aleatória por processo (invalida tokens em restart e multi-réplica).

### 1.5 Datas, Filtros, IA, Exportação & Training
- **`created_date` vs `creation_timestamp` (CRITICAL — `Frontend`/`PM`):** `EntityBase.cs:20` serializa `creation_timestamp`, causando `RangeError: Invalid time value` no `date-fns` em `Documents.jsx:210`, `DocumentDetail.jsx:144`, `DocumentCard.jsx:60`, `PendingApprovals.jsx:124`, `LegalCaseDetail.jsx:230,280`, `AuditLogs.jsx:172-173` e `PortalDocuments.jsx:62`, além de esvaziar a atividade em `Dashboard.jsx:75,79,83`.
- **`.filter({ id })[0]` ignorado silenciosamente (CRITICAL — `Frontend`/`PM`):** endpoints joined (`Legal*Endpoints`) não fazem bind de `id`, `status` ou `visibleInPortal`; `UploadDocument.jsx:23` e `LegalCaseDetail.jsx:47` podem carregar o registro errado.
- **`AiSettings` 100% quebrado (CRITICAL — `Frontend`/`PM`):** `useAiProvider.js:8` e `AiProviderForm.jsx:48,67` enviam `task_type` (`'config'`, `'save'`, `'test'`), mas `entityClient.js:96-105` só verifica `payload.action` (tudo cai em `/integrations/ai/execute`). Também há erro no path Axios (`error?.response?.data?.error`) e redirect para `/training` mesmo com `enableTraining === false` (`AiSettings.jsx:23`).
- **`legalApi.js:3-9,17,21-22` descarta `orderBy` e `$in` (HIGH — `Frontend`):** quebra deduplicação em `Publicacoes.jsx:107-109` e `ReviewErrors.jsx:31`.
- **Comparação estrita `===` entre string e number para IDs (HIGH — `Frontend`):** `LegalCaseDetail.jsx:99`, `ClientDetail.jsx:87,94`, `AccessManagement.jsx:131`, `RelatoriosBI.jsx:64-87`.
- **`DataExportCard.jsx:33-45` sempre exporta `[]` (HIGH — `PM`/`Frontend`):** espera `{ items, has_more, next_cursor }`, mas `legalApi` retorna array puro.
- **`AuditLogs.jsx:40,48-53,156-173` desalinhado (HIGH — `PM`/`Frontend`):** espera `document_title`, `user_name`, `user_email`, `created_date`, pede `pageSize: 500` (clamp backend `200`) e `AuditLog.create()` é no-op silencioso (`entityClient.js:86-89`).
- **`TrainingSession.jsx:130-145,282,390` (HIGH — `PM`):** calcula acerto no cliente e contorna `POST /sessions/answer`.
- **UI ausente para recursos existentes no backend (HIGH — `PM`):** `switchCompany` (`WorkspaceSwitcher.jsx` só alterna `juridico`/`estudos` e não invalida cache do React Query), `GET /api/v1/companies/pending-approvals` e `companies.require_mfa`.
- **Bugs de domínio/serviço backend (HIGH/MEDIUM — `.NET`/`DBA`):**
  - `DjenSyncService.cs:159-162,214-215,259-295`: `SyncMonitoredOabAsync` avança `LastSyncedAt = now` mesmo com erro nas páginas 2+ (perde publicações) e `SyncAllActiveOabsAsync` roda sem escopo RLS; `:397-401` usa índice local da página como fallback de `externalId`.
  - `BcbIndicesService.cs:99-123`: usa `double` para correção monetária jurídica → migrar para `decimal`.
  - `DatajudService.cs:115-116,128`: trunca CNJ > 20 dígitos.
  - `LegalQueryService`: `BuildPagedResult` omite `PageSize = limit`; `SubmitTrainingAnswerAsync` permite farm infinito de XP.
  - `ExternalAuthEndpoints.cs:290`: desserialização JSON sem tratamento de erro.
  - `MelloSilveiraTools.csproj:6-7`: descrição/tags omitem `Legal` e `Legal.Integrations`.
  - `tags` vs `tags_json`, `DocumentDetail.jsx:169` vs `UploadDocument.jsx:58`, `handleDelete` sem `try/catch`, drift de marca `LexVault` (`Sidebar.jsx:139`).

---

## 2. Brechas de Segurança, RLS, Rate-Limiting & Integridade

> [!IMPORTANT]
> Os achados específicos de conciliação bancária, idempotência/webhook Stone e segregação `src/Finance/` / `src/Accounting/` já constam na **Fase E.0** de [stone-banking-roadmap.md](./stone-banking-roadmap.md). Abaixo estão apenas os achados **adicionais ou de plataforma**.

### 2.1 Severidade CRÍTICA
- **Bypass total de rate limit via `X-Forwarded-For` (`.NET`):** `WebApi.Host/Program.cs:80-85` e `WebApi/DependencyInjection.cs:308-358` chamam `KnownIPNetworks.Clear()` e `KnownProxies.Clear()`.
  - *Correção:* configurar lista explícita de CIDRs/proxies confiáveis via settings.
- **Reset de MFA ativo sem step-up (`.NET`):** `POST /api/v1/auth/mfa/setup` (`MfaEndpoints.cs:144-153`) sobrescreve MFA habilitado para `IsEnabled = false, VerifiedAt = null` sem exigir código atual/reautenticação.
- **SSRF em `AiGatewayService` (`.NET`):** `CustomBaseUrl` (`AiGatewayService.cs:79-82,616,629,853-860`) aceita loopback, RFC1918 e `169.254.169.254`, e `FormatProviderError` vaza até 180 chars da resposta.
  - *Correção:* HTTPS-only, validação de IP pós-DNS no `ConnectCallback` bloqueando faixas privadas/metadata, e desabilitar auto-redirects.
- **Endpoint de fila global sem escopo nem `SuperuserOnly` (`.NET`):** `POST /api/v1/legal/banking/reconciliation/process-inbox` (`LegalBankingEndpoints.cs:283-294`) protegido apenas por `FinanceAccess`, sem tenant scope ou rate limit.
- **Roles de estudo com acesso total ao domínio jurídico sob RLS (`DBA`):** `Legal/0005:155-666` e `Common/0004:461` usam `NOT current_app_is_client_portal()`, concedendo a `estudante` e `admin_estudos` leitura/escrita em CRM, Processos, Documentos e Financeiro.
  - *Correção:* substituir por allow-list explícita `current_app_is_legal_staff()`.
- **Ausência de FKs compostas `(company_id, id)` (`DBA`):** `Legal/0001..0004` usam FKs simples (verificação de FK ignora RLS → risco de vinculação cross-tenant, agravado pela falta de checagem em `LegalFinanceService.cs:101-135,304-305`).

### 2.2 Severidade ALTA
- **Hardening de OAuth & JWT (`.NET`):** `state` CSRF ignorado quando omitido (`ExternalAuthEndpoints.cs:147-155`) ou inválido em `/link` (`217-221`); `redirectUri` arbitrário (`112-127`); `DecodeJwtPayload` de Outlook/Apple omite `iss`/`aud`/`exp` (`OAuthExternalAuthProviders.cs:79-94,222,334`).
- **TOTP replay & lockout ausentes (`.NET`):** janela de 90s sem anti-replay, sem bloqueio por força bruta, `/verify` ignora retorno de `TryUpdateAsync` em recovery code e `/disable` permite bypass apenas com senha (`MfaEndpoints.cs:188,199,246-265,305-323`).
- **Rate limiting ausente em rotas críticas (`.NET`):** `POST /webhooks/{provider}` anônimo (`ReadToEndAsync` sem limite de body), `GET /documents/download` anônimo, rotas de IA, proxies externos, `/members/invite` e `AuditLogsEndpoints` (`Program.cs:147-183`, `LegalBankingEndpoints.cs:36-56`, `LegalDocumentsEndpoints.cs:110-182`).
- **Downgrade silencioso de confidencialidade & fallback de API key (`.NET`):** `AiGatewayService.cs:115-118,335-351,405-408` rebaixa `"interno"`/`"confidencial"` e usa `FallbackAiApiKey` do host mesmo quando o tenant desativa (`Active == false`). Além disso, chave Gemini é enviada na query string `?key={apiKey}` (`AiGatewayService.cs:581`) → migrar para header `x-goog-api-key`.
- **Autorização e integridade de documentos (`.NET`):** `LegalDocumentsEndpoints.cs:49-55,88-100,126,156` usa `writePolicy: CompanyMember` (inclui `cliente`); `/download` não checa `user.Status == Active`, tenant do storage nem registra auditoria; `/download-url` gera token mesmo com `StorageEntryId` nulo.
- **Funções `SECURITY DEFINER` vulneráveis a `pg_temp` hijack (`DBA`):** todas as 16 funções em `Common/0004` (`189,203,220,246,263,273,301,315,343`), `Common/0005:18`, `Legal/0005:18,39` e `Legal/0006:176,254,295,341` usam `search_path = public` (trigger `enforce_bank_transactions_immutability:371-394` não define `search_path`). Padronizar `SET search_path = pg_catalog, public, pg_temp`.
- **Políticas RLS permissivas / incompletas (`DBA`):**
  - `financial_transactions_insert/update` (`Legal/0005:642-649`) abertas a roles não financeiras.
  - `legal_deadlines_select` (`Legal/0005:314-319`) sem guarda `confidentiality_level IN ('público', 'interno')` para ClientPortal.
  - `companies_select` (`Common/0004:408-414`) valida `m.is_active = TRUE` sem `m.status = 'active'` (vaza metadados para `pending_approval`/`suspended`).
  - `accept_company_invite` (`Common/0005:39-44,124-135`) faz `ON CONFLICT DO UPDATE` (ressuscita suspensos/sobrescreve roles), pula checagem do caller se `v_session_user_id IS NULL` e não valida `access_level`.
- **Destruição de trilha de auditoria via `ON DELETE CASCADE` (`DBA`):** `case_movements.case_id`, `case_tasks.case_id`, `case_comments.user_id`, `legal_deadlines.case_id`, `document_comments.user_id`, `document_requests.client_id` e `company_id` em `0001..0006`.

### 2.3 Severidade MÉDIA / BAIXA
- `AccountRecoveryEndpoints.cs:77-110,127,141-143,197-230` e `CompaniesEndpoints.cs:463`: enumeração por timing, tokens ilimitados, checagem fraca de senha, sem revogação de sessão/auditoria, service locator `RequestServices.GetService<IEmailService>()`.
- `CompaniesEndpoints`: enumeração 404/200 em convite, falta validação de `Role`/`AccessLevel`/`Status`, falta guard de último admin e `update+audit` não transacional.
- `ExternalAuthService.cs:306-318`: inserts de usuário e `external_login` fora de transação.
- `LegalFinanceService.cs:298-307`: falta checagem de tenant no comprovante (`receipt`).
- `AiGatewayService.cs:798-808`: `MaskPii` mascara apenas CPF/CNPJ/email.
- `Program.cs:31-32` / `WebApi/DependencyInjection.cs:147`: `MaxRequestBodySize` elevado globalmente + `SaveToken = true`.
- `user_action_tokens` sem RLS e `audit_logs_insert` aceitando inserts anônimos com `NULL` (`DBA` M8); `ApplyScopeParameters` assimétrico para `CompanyId` nulo (`PostgresRepository.cs:445-468`).
- `CHECK`/`UNIQUE` ausentes (planos, `access_level`, valores positivos, `expires_at > creation_timestamp`, `questions_correct <= questions_answered`, consistência `is_deleted`/`deleted_at`, única opção `is_correct`) e papel de migration exigindo `BYPASSRLS` (`DBA` M6/L12).

---

## 3. Otimizações de Recursos Computacionais

### 3.1 PostgreSQL & Acesso a Dados
- **Eliminar fan-out per-row em RLS (`DBA` C2 — Alto Impacto):** `current_app_is_portal_client(client_id)` e `current_app_is_portal_case(case_id)` (`Legal/0005:13-57`) disparam 10+ lookups aninhados por linha (`legal_deadlines_select:317-318` chama ambas).
  - *Otimização:* `current_app_company_role()` com `JOIN` único (`0004:241-256`) + funções set-returning `current_app_portal_client_ids()` / `current_app_portal_case_ids()` avaliadas como InitPlan (`IN (SELECT ...)`).
- **Índices & SARGability (`DBA` H6–H8, M4–M5, L1):**
  - `ux_users_email_lower` (`Common/0004:36-38`) vs `email = @Email` em `UserFilter.cs:21-22` → Seq Scan garantido. Alinhar query para `LOWER(email) = LOWER(@Email)`.
  - Criar índices GIN `pg_trgm` para `ILIKE '%search%'` (`LegalQueryService.cs:55,81,156,180,451,472`) e remover `LEFT JOIN clients` no `countSql` quando `search` for nulo.
  - Trocar `COALESCE(due_date, creation_timestamp::date)` (`LegalQueryService.cs:283`, `LegalFinanceService.cs:710-711,796`) por expressão SARGable `(creation_timestamp AT TIME ZONE 'UTC')::date` + índice parcial.
  - Adicionar índices compostos/covering e de FKs (proteção de `RESTRICT`), e remover índices redundantes (`ix_user_access_levels_company`, `ix_question_options_question`, sobreposição `court_holidays`/`exam_contests`).
- **Round-trips & Pool de Conexões (`.NET` / `DBA`):**
  - `UserContextMiddleware.cs:53,73,80-108`: reduzir **3 round-trips sequenciais → 1** por requisição autenticada (único `LEFT JOIN` ou cache 15–30s com invalidação).
  - Remover loops N+1 de INSERT em `LegalFinanceService.cs:139-166`, `LegalQueryService.cs:852-901` (`ImportQuestionsAsync` 1+N+M) e `DjenSyncService.cs:168-206`.
  - Corrigir `PostgresSqlProvider.BulkInserts` (`PostgresSqlProvider.cs:46,61-62`): cache ilimitado por `entities.Length`, `[]` gera SQL inválido sob chave `0` e falta chunking para o limite de 65.535 parâmetros.
  - `ExistAsync<TEntity,TFilter>` (`PostgresRepository.cs:96-105`): trocar `COUNT(1)` por `SELECT 1 ... LIMIT 1`.
  - `CreateUpdateSql` (`PostgresSqlProvider.cs:290-300`): parar de sobrescrever `creation_timestamp`; passar `ExecuteInTransactionAsync` e `GetAsync` pelo `resiliencePipeline`/timeouts.
  - `GetDashboardSummaryAsync`: consolidar 10 subqueries escalares em agregação única; `GetFinanceSummaryAsync`/`GetReportsSummaryAsync`: consolidar 4 scans usando `GROUPING SETS` (`LegalFinanceService.cs:835-965`).
  - `CompaniesEndpoints` `GET /mine` N+1 e listas ilimitadas em `/members` e `/pending-approvals`.

### 3.2 CPU, Memória (LOH) & Rede Backend
- **Bufferização LOH:** substituir `ReadAsStringAsync` por streaming `JsonSerializer.DeserializeAsync` / `ReadAsStreamAsync` em BCB, BrasilAPI, DataJud, DJEN e AI.
- **CSV sem segurar conexão/transação:** streaming com `ArrayPool`/escrita direta em `LegalFinanceService.cs:757-832,1032-1047` (hoje aloca `string[12]` + LINQ por linha).
- **Cache & limites externos:** adicionar cache em `BrasilApiService`, limitar janela de datas do BCB e tamanho de prompt em `MovementsExplain`.
- **Alocações menores:** `BcbIndicesService.cs:247-251` (slice vs `Split('/')`), `TotpService.cs:91,113,263` (reusar `AesGcm` e array exato de bytes).

### 3.3 Bundle Frontend, Payload & Docker
- **Code splitting (`-40–60%` JS inicial):** 0 usos de `React.lazy()` em 38 páginas (`App.jsx:10-51`); `chunkSizeWarningLimit: 1200` mascara chunk principal de **`962 kB`**.
- **Over-fetching (`-85–95%` payload):** hoje o cliente baixa **7.800+ linhas** (`Dashboard`: 1.100, `Financeiro`: 1.200, `RelatoriosBI`: 5.500) em vez de consumir os endpoints agregados já prontos (`/dashboard/summary`, `/finance/summary`, `/finance/reports`).
- **Cache & requests duplicados:** React Query com `staleTime: 0` + chamada triplicada a `/auth/me`; `withDualCase` faz clone recursivo profundo em todo payload (`keysToSnake` sem uso).
- **Dependências pesadas/duplicadas em `package.json`:** `moment` + `date-fns`, **3 libs de toast** (`react-hot-toast`, `sonner`, `@radix-ui/react-toast`), `three`, `react-leaflet`, `@stripe/*`, `react-quill`, etc. *(confirmar remoção via `npx knip`)*.
- **Dockerfile (`Legal.WebUi` / `WebApi.Host`):**
  - `COPY src/ src/` antes do `dotnet restore` invalida cache de layer a cada edição.
  - Faltam `.dockerignore` e cópia de `Directory.Build.targets`.
  - Falta `--no-restore` no `dotnet publish`; `--self-contained true` infla imagem desnecessariamente.
  - Container roda como `root` em vez de `USER $APP_UID`.
  - Fallback `else npm install` (`Dockerfile:9`) deve virar `npm ci` estrito.

---

## 4. Redução de Complexidade Acidental & Volume de Código

| Camada | Economia Estimada | Principais Oportunidades |
| :--- | :---: | :--- |
| **Backend (`.NET`)** | **~550–620 LOC** | Trocar 46× `await Task.FromResult(...).ToHttpResultAsync()` por `.ToHttpResult()`; corrigir violação de `AGENTS.md` `internal static OAuthProviderHttpHelper` (`OAuthExternalAuthProviders.cs:15`); deduplicar `ExtractDigits` (3×), `FormatCnj` (2×), Base64Url (4× → `System.Buffers.Text.Base64Url`), builders de query/JSON & `InsertAuditLogAsync` em `LegalQueryService`, CRUD em `LegalIntegrationsEndpoints` (~100 LOC), `BrasilApiService` (5× `GetJsonAsync`), bloco email-send/devToken (3×), extração de claims em `LegalBankingEndpoints` (12×); remover branch morto em `UserContextMiddleware`, `'parcial'` morto (`LegalFinanceService.cs:792`), `'publico'` morto (`Legal/0005:181`), `companyId ?? txCompanyId` morto e `UpsertAsync` duplicado. |
| **Frontend (`React`)** | **~800–1.100 LOC** | Quebrar o monólito `ReconciliationPanel.jsx` (1.630 LOC) + extrair `CopyableField`; remover código morto (`DataMigration.jsx`, `OAuthConsent.jsx`, fluxo SMS MFA); mesclar `SearchDocuments` + `ArchivedDocuments` em `Documents`; mesclar `RoleManagement` + `AccessManagement`; aposentar o shim `entityClient.js`; deduplicar `PROVIDER_LABELS`. |
| **Testes (`xUnit`)** | **~600 LOC** (+ **3–4×** Docker mais rápido) | Unificar 4 startups redundantes de `Testcontainers.PostgreSql` (~350 LOC) em fixture compartilhada `[CollectionDefinition("Postgres")]`; consolidar 8 classes duplicadas `Fake/Mutable/FixedTimeProvider`, 2 `StubHttpMessageHandler`, 8 usos fora de `WebApiTestSettingsFactory.CreateResilienceSettings()`, 6 `JwtSettings` inline, 4 helpers async-stream e 2 `FakeResponseTrailersFeature`. |
| **Total Estimado** | **~1.950–2.500 LOC** | Ganho simultâneo de legibilidade, tempo de build/CI e aderência ao `AGENTS.md`. |

---

## 5. Gaps de QA & CI/CD

### 5.1 Cobertura HTTP/RLS Ausente (CRITICAL)
- **Zero testes HTTP de integração** para todos os 12 grupos de endpoints das Fases 2/4/5/6 (apenas `POST /mfa/disable` é testado); `WebApiHostAndQuickstartTests.cs:596-641` omite os 12 grupos.
- **Sem cobertura negativa para:**
  - `state` CSRF em `ExternalAuthEndpoints.cs:147-155,217-221`.
  - `POST /webhooks/{provider}` (`202`/`200`/`401` e precedência de headers).
  - `public.accept_company_invite` E2E (`P0002`, `42501`, `22023`).
  - Acesso de escrita/leitura de `cliente`, `estudante` e `admin_estudos` nos grupos Legal (`LegalSchemaAndRlsIntegrationTests.cs:202-229` valida apenas `SELECT`).

### 5.2 Pipeline CI & Qualidade de Testes (HIGH / MEDIUM)
- **`release_candidate.yml:16-25`:** `paths:` omite `*.jsx`, `*.tsx`, `*.css`, `*.html`, `package*.json`, `Dockerfile`, `docker-compose.yml` e `*.sql`.
- **Faltam jobs de CI para `Legal.WebUi`:** `npm ci`, lint, typecheck, `npm run build`, checagem zero-`@base44` e `docker build`.
- **Cobertura sem gate:** `release_candidate.yml:136-140` coleta cobertura sem publicar nem exigir threshold. Comentário em `coverlet.runsettings:8-11` ainda diz "8" pacotes (agora são 10; `Legal` é coletado via denylist).
- **Testes frágeis / anti-patterns:** mutação via reflection `SetEntryAssembly` (`WebApiDependencyInjectionTests.cs:134-160`), testes `File.ReadAllText` em `HostCoexistenceRoutingTests.cs:34-105,162-172`, reflection em métodos privados de `LegalFinanceService` (`LegalFinanceAndSecurityTests.cs:29-96`) e sync-over-async `.GetAwaiter().GetResult()` (`LegalIntegrationsServicesTests.cs:202`).

---

## 6. Plano de Execução Priorizado em 4 Ondas

> [!TIP]
> Cada onda pode ser executada, validada e commitada de forma independente na branch `feature/jurisvault-dotnet-migration`, preservando zero conflito com as alterações locais em `src/Engineering/**`.

| Onda | Foco | Escopo Consolidado | Critério de Pronto (DoD) |
| :--- | :--- | :--- | :--- |
| **Onda 1** | **Bloqueadores Críticos (Auth, Segurança, RBAC, Portal & Docs)** | `_stateCache` Singleton TTL; `IHttpClientFactory` correto; `KnownProxies`/CIDRs + rate limits; `/mfa/setup` step-up + anti-replay; SSRF + `x-goog-api-key` + no-downgrade em `AiGatewayService`; `process-inbox` `SuperuserOnly`; `DocumentDownloadTokenService` sem chave aleatória; alinhar roles UI↔DB, `CurrentUserInfo`, `visible_in_portal`, `creation_timestamp`, `/companies/members`, upload/download storage, `.filter({ id })`, `AiSettings`, `legalApi` (`orderBy`/`$in`), `DataExportCard`, `TrainingSession`, `DjenSyncService` (`LastSyncedAt`), `BcbIndicesService` (`decimal`). | Build limpo + 0 falhas em UnitTests `Common`+`Legal` + `npm run build` + fluxos manuais/automatizados de OAuth, MFA, Portal, Documentos e IA validados. |
| **Onda 2** | **Fase E.0 Bancária + Hardening SQL/RLS** | Executar [stone-banking-roadmap.md](./stone-banking-roadmap.md) Fase E.0 + novas migrations para: `current_app_is_legal_staff()` (isolar `estudante`/`admin_estudos`), FKs compostas `(company_id, id)`, `SET search_path = pg_catalog, public, pg_temp` nas 16 funções `SECURITY DEFINER` + trigger, RLS financeiro/deadlines/`companies_select`/`user_action_tokens`/`audit_logs_insert`, hardening de `accept_company_invite`, troca de `CASCADE` por `RESTRICT` em auditoria e `CHECK`/`UNIQUE` ausentes. | Migrations aplicadas do zero em `Testcontainers.PostgreSql` + testes RLS negativos para `cliente`, `estudante` e cross-tenant. |
| **Onda 3** | **Performance SQL, Middleware, Bundle & Docker** | RLS InitPlan set-returning (`current_app_portal_*_ids`); `LOWER(email)`, `pg_trgm`, SARGability `creation_timestamp`, índices compostos/FKs; `UserContextMiddleware` 3→1 round-trip; batch inserts + fix `BulkInserts` + `ExistAsync` `LIMIT 1` + `GROUPING SETS`; streaming JSON/CSV; `React.lazy()` + consumo de endpoints SQL agregados em Dashboard/Financeiro/BI + `staleTime` + limpeza de deps (`npx knip`); hardening `Dockerfile` (`.dockerignore`, layer cache, `--no-restore`, `npm ci`, `USER $APP_UID`). | Queda mensurável de chunk JS, payload HTTP e planos `EXPLAIN` (sem Seq Scan em email/busca/RLS) + `docker build` não-root verde. |
| **Onda 4** | **Simplificação de LOC + Cobertura HTTP & CI** | Eliminar ~1.950–2.500 LOC (`.ToHttpResult()`, `Base64Url`, `OAuthProviderHttpHelper` em DI, deduplicação backend/frontend, split `ReconciliationPanel.jsx`, merge páginas, remoção de código morto); fixture compartilhada `PostgresContainerFixture`; testes HTTP de integração para os 12 grupos de endpoints + negativos CSRF/webhook/invite/`cliente`; atualizar `release_candidate.yml` (paths, `Legal.WebUi`, `docker build`, coverage gate) e `coverlet.runsettings` / `.csproj`. | 12/12 grupos com testes HTTP + CI cobrindo backend, React e Docker + tempo de execução Docker ~3–4× menor. |
