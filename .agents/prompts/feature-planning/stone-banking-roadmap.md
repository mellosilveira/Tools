# Roadmap Completo (Auditado): Módulo Financeiro/Contábil Apartado & Integração Bancária (Stone → Multibanco)

Este documento consolida o planejamento **auditado por dois especialistas independentes** (`fintech-product-and-compliance-reviewer` e `principal-fintech-systems-engineer`) contra o código real da Fase 6, unindo:

1. **Fase E.0 — Correções Prévias Obrigatórias na Base da Fase 6** (bugs reais já existentes no código atual detectados na auditoria).
2. **Extração do Módulo Financeiro (`src/Finance/`) e Contábil (`src/Accounting/`) 100% apartados**, reutilizáveis fora do Jurídico.
3. **Go-Live bancário real em produção**, começando pela **Stone** (OpenBank + Pagar.me V5) até **Cash-Out seguro (v2)** e **Multibanco / Open Finance BYOK**.

```mermaid
flowchart LR
    E0["Fase E.0: Correções Críticas<br/>na Base da Fase 6"] --> E["Fase E: Extração Apartada<br/>src/Finance/ + legal_finance_links"]
    E --> A["Fase A: Parceria Stone,<br/>Compliance, Licença & KMS"]
    A --> B["Fase B: Go-Live Técnico<br/>OpenBank + Pagar.me V5"]
    B --> C["Fase C: Cash-Out Seguro (v2)<br/>FIDO2/OCRA + Maker-Checker"]
    B --> F["Fase F: Módulo Contábil & Fiscal<br/>src/Accounting/ + NFS-e"]
    C --> D["Fase D: Expansão Multibanco<br/>Inter, Cora & Open Finance BYOK"]
    F --> D
```

---

## Visão Estrutural Alvo (Grafo de Dependências)

```mermaid
flowchart TD
    Common["src/Common/*<br/>(Core, Database, Migrator, WebApi, Plugins)"]
    Finance["src/Finance/MelloSilveiraTools.Finance<br/>(AR/AP, Counterparties, Bancos, PaymentEvents, Conciliação, BCB)"]
    FinInt["src/Finance/MelloSilveiraTools.Finance.Integrations<br/>(IBankProvider, IPaymentProviderV2, IPayoutProvider,<br/>OFX, Stone, Pagar.me V5, Inter, Cora, OpenFinance)"]
    Accounting["src/Accounting/MelloSilveiraTools.Accounting<br/>(Plano de Contas, Partidas Dobradas, Retenções, DRE, NFS-e)"]
    Legal["src/Legal/MelloSilveiraTools.Legal<br/>(Processos, FeeAgreement, TimeEntry, legal_finance_links, portal_invoices_view)"]
    LegalInt["src/Legal/MelloSilveiraTools.Legal.Integrations<br/>(AI BYOK, DataJud, DJEN, BrasilAPI, Access)"]
    Host["src/Hosts/MelloSilveiraTools.WebApi.Host<br/>(EnableFinance, EnableAccounting, EnableLegal, EnableEngineering)"]

    Finance --> Common
    FinInt --> Finance
    Accounting --> Finance
    Legal --> Common
    Legal --> Finance
    LegalInt --> Legal
    Host --> FinInt
    Host --> Accounting
    Host --> LegalInt
```

> [!NOTE]
> Os pacotes `Finance`, `Finance.Integrations` e `Accounting` permanecem **`IsAotCompatible=true`** e **zero dependência** de `Engineering`/`Optimizations`/ALGLIB. O meta-package `src/MelloSilveiraTools/MelloSilveiraTools.csproj` precisa ser atualizado explicitamente na extração (e corrigir o *drift* de versão em `AGENTS.md`, que cita `2.0.0-thesis-softtissue-rc01` enquanto `Directory.Build.props:20` está em **`3.0.1`**).

---

## Fase E.0 — Correções Prévias Obrigatórias na Base da Fase 6 *(Pré-requisito de Go-Live e Extração)*

A auditoria encontrou **bugs e brechas reais** já presentes no código da Fase 6 que **DEVEM ser corrigidos antes** de ligar credenciais reais da Stone ou extrair `src/Finance/`:

| Severidade | Defeito encontrado (arquivo:linha) | Correção obrigatória |
| :--- | :--- | :--- |
| **CRITICAL** | **Workers quebram silenciosamente sob `FORCE RLS`:** `SetTransactionCompanyScopeAsync` ([`BankingReconciliationService.cs`](../../../src/Legal/MelloSilveiraTools.Legal.Integrations/Banking/BankingReconciliationService.cs#L1504-L1515)) seta `app.current_company_id` **sem** `app.current_company_role`; `SyncAllActiveBankAccountsAsync` (`684-687`) consulta `bank_accounts` sem escopo; `WebhookInboxProcessorBackgroundService.cs:38-53` engole `!result.Success`. | Criar helper `SECURITY DEFINER` `list_active_connected_bank_accounts()`, setar `app.current_company_role` (`'financeiro'` ou role dedicada `'system_worker'` permitida no RLS) e logar falhas no worker. |
| **CRITICAL** | **Hijack e *shadowing* de webhook cross-tenant:** `uq_webhook_events_provider_external` ([`0006`](../../../src/Common/MelloSilveiraTools.Database.Migrator/Scripts/Legal/0006_create_banking_and_reconciliation.sql#L153)) é **global** (Tenant A pode suprimir evento real do Tenant B); `resolve_company_id_by_external_charge` (`0006:247-277`) sobrescreve `company_id` sem validar `provider` (`BankingReconciliationService.cs:1015-1024`). | Vincular cada webhook via `webhook_token_hash` (SHA-256) na conexão; trocar unicidade para **`(bank_connection_id, external_event_id)`**; proibir o worker de re-resolver `company_id` do payload; adicionar `UNIQUE (company_id, payment_provider, external_charge_id)`. |
| **CRITICAL** | **Subcobrança de 12× em `partido_mensal`:** `LegalFinanceService.cs:976-978` trata `fee_agreements.total_value` como valor **mensal**, mas `BankingReconciliationService.cs:838-840` divide `TotalValue / InstallmentsCount` (R$ 5.000/mês × 12 vira assinatura de R$ 416,67!) e não persiste `external_subscription_id` (`859-874`). | Unificar contrato (`monthly_amount` vs `total_value`), persistir `external_subscription_id` em `fee_agreements`, enviar `Idempotency-Key` e cancelar cobrança/assinatura anterior em troca de status. |
| **CRITICAL** | **Dupla contagem de caixa e falha em `order.paid`/estornos:** webhook grava `wh_{externalEventId}` em `bank_transactions` na conta de menor `id` (`BankingReconciliationService.cs:1036,1708`), que **não deduplica** com o `FITID`/ID real do OFX/Stone (`0006:91`). [`PagarMePaymentProvider.cs`](../../../src/Legal/MelloSilveiraTools.Legal.Integrations/Banking/PagarMePaymentProvider.cs#L334-L364) lê `data.id` (`or_*`) em `order.paid` (nunca casa com `ch_*`), força `Direction = Credit` e ignora `refunded`/`chargedback`/`payment_failed`/`expired`/`underpaid`/`overpaid`. | Separar eventos de gateway em **`payment_events` / `settlement_batches`** (mantendo `bank_transactions` **exclusivamente** para linhas reais de extrato bancário ou conta transitória de gateway); extrair `data.charges[0].id` / `payment_method` em `order.*`; adicionar `RefundChargeAsync` e nunca marcar exceção como `processed` silencioso (`1101`). |
| **CRITICAL** | **Double-settlement, falta de `FOR UPDATE` e bypass global de `hasPartial`:** `ReconcileManualAsync` (`BankingReconciliationService.cs:1766,1792`) não usa `FOR UPDATE`, não subtrai alocações anteriores nem filtra status aberto; `SettleFinancialTransactionRowAsync` (`1898`) falha *após* inserir conciliação; uma única linha `'pagamento_parcial'` desabilita a checagem exata no **lote inteiro** (`109,133-134,156,185`). | Travar linhas em ordem determinística (`ORDER BY id FOR UPDATE`), checar saldo remanescente e `direction` **por transação**, adicionar `UNIQUE (bank_transaction_id, financial_transaction_id)` e CHECK `(adjustment_amount = 0 OR adjustment_reason IS NOT NULL)` em `financial_reconciliations`. |
| **CRITICAL** | **Payload `credit_card` incompleto, `Idempotency-Key` ausente e overflow de `int`:** `PagarMePaymentDto` (`BankingModels.cs:530-533`) omite `credit_card`; PIX hardcoda `expires_in=86400` (`PagarMePaymentProvider.cs:75`); `POST /orders`/`/subscriptions` sofrem retry Polly sem `Idempotency-Key`; `ToCents` (`514-515`) usa `(int)` (overflow > R$ 21,4M); `parsed.Amount ?? match.Value.ftAmount` (`1039`) fabrica match exato sem valor. | Implementar DTO `credit_card` tokenizado (SAQ-A), derivar `expires_in` de `DueDate`, enviar `Idempotency-Key` persistido, trocar `ToCents` para `checked (long)` positivo e bloquear auto-reconciliação quando `parsed.Amount` for `null`. |
| **HIGH** | **Hash OFX não determinístico & watermark/paginação quebrados:** `OfxStatementParser.cs:293` usa `string.GetHashCode()` (randomizado por processo!); `ImportOfxAsync` (`BankingReconciliationService.cs:524`) avança `last_synced_at = now` e sobrescreve saldo com OFX antigo; `SyncBankAccountAsync` (`603-635`) lê apenas **1 página** e descarta páginas 2..N. | Usar **SHA-256 determinístico** (índice + data + valor + memo), separar watermark de OFX vs. API, só atualizar saldo se `LedgerDate > LastSyncedAt`, e paginar `NextCursor` até `null` (com teto de segurança). |
| **HIGH** | **Lease/backoff de webhooks inexistentes:** `claim_pending_webhook_events` (`0006:279-325`) mantém `status = 'pending'` (múltiplas réplicas duplicam processamento) e `MarkWebhookFailedAsync` (`1480`) manda direto para `'failed'` na 1ª tentativa. | Adicionar `status = 'processing'`, `locked_until`, `next_attempt_at`, *exponential backoff* e limite `max_attempts` → DLQ (`'failed'`). |
| **HIGH** | **Mutação destrutiva de `amount` & histórico:** `LegalFinanceService.cs:301` muta `financial_transactions.amount` no pagamento parcial; `financial_reconciliations` permite `UPDATE`/`DELETE` e usa `ON DELETE CASCADE` (`0006:115-116`); `financial_transactions` permite hard `DELETE` (`0005:651-654`); `GetFinanceSummaryAsync:645-650` e `GetReconciliationCandidatesAsync:1190` omitem `'parcial'`/`'estornado'`. | Tornar `financial_reconciliations` *append-only* com `reversal_of_id` e **`ON DELETE RESTRICT`**; preservar `amount` original (usar `paid_amount`/filhos de liquidação) e atualizar KPIs/candidatos para `'parcial'`/`'estornado'`. |
| **HIGH** | **`reembolso_custa` somado como receita:** `LegalFinanceService.cs:645-646,705,914` trata reembolso de custas processuais como receita/lucratividade (infla DRE, base tributária e dispararia NFS-e indevida!). | Classificar `reembolso_custa` como **adiantamento/ativo transitório** (excluído de receita, DRE e gatilho de NFS-e). |
| **MEDIUM** | **Higiene & validações:** `StoneBankProvider.cs:209,235` assume reais decimais (confirmar centavos vs. reais no sandbox); `OfxStatementParser.ParseAsync:26-33` sem limite de tamanho de stream; `bank_connections` sem `CHECK (provider IN ...)`; falta `SET search_path = public` em `enforce_bank_transactions_immutability` (`0006:371`); falta `AND company_id = @CompanyId` em `LegalFinanceService.cs:238,306`; `resolvedCompanyId` morto em `LegalFinanceService.cs:374`. | Validar unidade monetária no sandbox, impor limite de bytes no OFX, adicionar `CHECK`, `SET search_path = public`, defesa em profundidade `company_id` nas queries e remover código morto. |

---

## Fase E — Extração do Módulo Financeiro Apartado (`src/Finance/`)

### E.1. Divisão de Responsabilidades entre Pacotes

| Pacote | O que migra / nasce nele | O que permanece em `src/Legal/` |
| :--- | :--- | :--- |
| **`MelloSilveiraTools.Finance`** | `counterparties`, `cost_centers`, `financial_categories`, `financial_transactions` (sem colunas jurídicas; status `'pendente'`, `'parcial'`, `'pago'`, `'atrasado'`, `'estornado'`, `'cancelado'`), planos recorrentes, `bank_accounts`, `bank_connections`, `bank_transactions`, `payment_events`, `settlement_batches`, `financial_reconciliations` (*append-only*), `webhook_events` (com lease/backoff), `payout_orders` (v2), calculadora monetária/`BcbIndices`, conciliação *Gross-to-Net*, rotas **`/api/v1/finance/...`** e flag **`HostModulesSettings.EnableFinance`**. | `FeeAgreement` (regras OAB, `exito_quota_litis`, `partido_mensal`), `TimeEntry` processual (`BillTimeEntriesAsync`), adiantamento/reembolso de custas e `legal_finance_links` + `portal_invoices_view`. |
| **`MelloSilveiraTools.Finance.Integrations`** | `IBankProvider` (read-only), **`IPaymentProviderV2`** (multi-tenant com `PaymentProviderRequestContext` + `RefundChargeAsync`), `IPayoutProvider` (segregada v2), `OfxStatementParser`, `StoneBankProvider`, `PagarMePaymentProvider`, workers `PeriodicTimer` e webhook **`POST /api/v1/finance/webhooks/{provider}/{connectionWebhookToken}`** (token armazenado apenas como **`webhook_token_hash` SHA-256** e redigido dos logs HTTP/Serilog/OTel!). | `AiGatewayService`, `DatajudService`, `DjenSyncService`, `BrasilApiService` e `UserAccessService`. |
| **`MelloSilveiraTools.Finance.WebUi`** *(ou `/finance/`)* | UI standalone compartilhando componentes Radix/shadcn com `Legal.WebUi`. | Aba `"Financeiro"` do JurisVault consome `/api/v1/finance/...` via bridge `legal_finance_links`. |

> [!IMPORTANT]
> **Compatibilidade NuGet (`EnablePackageValidation=true`):** `MelloSilveiraTools.Legal.Finance` hoje é um *namespace* dentro de `MelloSilveiraTools.Legal` (e `IBankProvider`/`IPaymentProvider` moram em `MelloSilveiraTools.Legal.Integrations`). **Não** é possível combinar `[TypeForwardedTo]` + `[Obsolete]` + alteração de assinatura na mesma interface sem quebrar `CP0002`/`CP0006`. Escolha explícita:
> - **Caminho compatível (3.x):** manter `IPaymentProvider` v1 intacta via *default interface/adapter* e criar **`IPaymentProviderV2`** em `Finance.Integrations`; **ou**
> - **Caminho limpo (4.0.0):** *major version bump* coordenado em `Directory.Build.props` (sem *type-forwarding* de assinatura alterada).

### E.2. Desacoplamento de FKs Jurídicas, FKs Compostas & `ClientPortal` Seguro
- Em `src/Finance/`, **`financial_transactions` NÃO possui** `case_id`, `fee_agreement_id`, `client_id`, **`receipt_document_id`** (hoje em [`Legal/0003`](../../../src/Common/MelloSilveiraTools.Database.Migrator/Scripts/Legal/0003_create_legal_finance_and_settings.sql#L65) — quebraria `EnableFinance=true, EnableLegal=false`!) nem `ck_financial_transactions_type` jurídico.
- Usa `counterparty_id`, `direction` (`'receivable'` | `'payable'`), `category_id`, `cost_center_id`, `receipt_storage_entry_id` (Common), vínculo polimórfico `(source_context, source_entity, source_id)` e **FKs compostas `(company_id, id)`** em todas as tabelas relacionadas (`bank_connections`, `bank_transactions`, `financial_reconciliations`, `legal_finance_links`) para impedir links cross-tenant mesmo em erro de código.
- Em `src/Legal/`, cria-se **`legal_finance_links`** (`company_id`, `financial_transaction_id`, `client_id`, `case_id`, `fee_agreement_id`, `legal_document_id`, `visible_in_portal`, todas com FK composta `(company_id, ...)`).
- **RLS `ClientPortal` via View restrita (`portal_invoices_view`):** bloquear `SELECT` direto do papel `'cliente'` em `financial_transactions` (que exporia `cost_center_id`, `category_id`, `source_*`, `external_charge_id`) e expor **apenas** `portal_invoices_view` filtrando `ft.company_id = lfl.company_id = current_app_company_id()`, `ft.direction = 'receivable'`, `ft.is_deleted = FALSE`, `lfl.visible_in_portal = TRUE` e vínculo ativo `portal_user_id`. Quando `EnableLegal = false`, acesso de portal em `Finance` é *default-deny*.
- **Backfill obrigatório em `0007`:** preencher `visible_in_portal = TRUE` explicitamente para os 4 tipos recebíveis jurídicos já existentes (evitando sumir com faturas antigas no portal).

### E.3. Estratégia Segura de Migração DbUp (`public.schemaversions`) — Sem Colisão Alfabética!
> [!WARNING]
> O [`MigratorEngine.cs`](../../../src/Common/MelloSilveiraTools.Database.Migrator/MigratorEngine.cs#L50-L56) atual ordena scripts **alfabeticamente** (`Common < Finance < Legal`). Um `Finance/0001` ingênuo **quebraria tanto bancos novos quanto bancos já migrados** (porque `Legal/0003` e `Legal/0005` esperam `client_id` e `transaction_type`).

1. Refatorar `MigratorEngine.cs` para executar grupos com **ordem explícita (`RunGroupOrder`)**, nunca alfabética.
2. **Banco novo `EnableFinance=true, EnableLegal=false` (`MigrationContext.Finance`):** executa `Common` → `Finance/0001..` (nunca cria tabelas `Legal`).
3. **Banco novo com `Legal`:** executa `Common` → `Finance/0001..` → `Legal_V2/0001..` (ou executa a trilha legada `Common` → `Legal/0001..0006` → `Legal/0007_decouple_legal_finance_bridge.sql` de forma unificada e idempotente).
4. **Banco legado existente (`Legal/0001..0006` já em `schemaversions`):** **`Legal/0007_decouple_legal_finance_bridge.sql`** roda **após** `0006`: cria `counterparties` (backfill de `clients`), cria `legal_finance_links` (backfill de `client_id`/`case_id`/`fee_agreement_id`/`receipt_document_id`/`visible_in_portal`), migra `financial_transactions`, recria a política RLS de `financial_transactions` + `portal_invoices_view`, valida `COUNT(*)` idêntico e **só então** remove `client_id`, `case_id`, `fee_agreement_id`, `receipt_document_id`, `transaction_type`, `ck_financial_transactions_type` e índices legados. Nunca alterar scripts já gravados em `schemaversions`.

---

## Fase A — Parceria Comercial, Compliance, Licença & Credenciamento Stone

1. ***Stone Partner Program* (*Partner Hub*):** sandbox oficial, homologação assistida e selos (*Official → Prime*), com pitch focado em **Conta PJ + TPV recorrente** (escritórios e PMEs). Multibanco/OFX entra como facilitador de migração.
2. **PCI-DSS SAQ-A & LGPD:**
   - **SAQ-A:** zero PAN/CVV no backend; tokenização/checkout hospedado do Pagar.me V5.
   - **LGPD:** criar RPC `SECURITY DEFINER` de **anonimização/mascaramento** (auditada em `audit_logs`) para `webhook_events.payload_json`, `signature_header` e colunas pessoais de `bank_transactions` (`raw_payload_json`, `counterparty_document`) — hoje `trg_bank_transactions_immutable` (`0006:371-394`) bloquearia qualquer mascaramento LGPD — sem nunca alterar `amount`, `occurred_at` ou `external_transaction_id`.
3. **Licença `GPL-3.0-or-later` (Atenção a `Directory.Build.props:16,68`):**
   - Hoje `Directory.Build.props` empacota `LICENSE` (`GPL-3.0-or-later`) em **todos** os pacotes NuGet, não apenas em `Optimizations` (ALGLIB `GPL-2.0-or-later`).
   - Backend SaaS puro não dispara distribuição GPL-3.0, **mas JS/WASM enviado ao navegador (`Finance.WebUi`/`Legal.WebUi`) e entregas Docker/on-prem a bancos configuram distribuição**.
   - Se houver plano de licenciamento comercial separado para `Finance`/`Accounting`, migrar para `<PackageLicenseExpression>` por projeto, nunca referenciar o meta-package `MelloSilveiraTools` a partir de `Finance`/`Accounting`, manter SBOM automatizado e adotar CLA/DCO para contribuições externas.
4. **KMS/Vault & Rotação *Dual-Key*:**
   - Segredos e certificados mTLS em Azure Key Vault / AWS Secrets Manager / Vault.
   - Implementar `previous_webhook_secret_encrypted` + `key_version` em `bank_connections` (janela *dual-key* de 7 dias) e redigir `{connectionWebhookToken}` de todos os logs HTTP/Serilog/OTel.

> [!IMPORTANT]
> Confirme no *Partner Hub* se a homologação exige HTTP **`200 OK` estrito** (`Return200OkOnWebhook = true`) nos webhooks.

---

## Fase B — Go-Live Técnico: Stone OpenBank & Pagar.me V5

1. **Onboarding Multi-Tenant:** fluxo self-service OAuth/API Key por empresa, renovação automática de token e `PaymentProviderRequestContext` (`ByokDirect` vs. `PlatformSplit`).
2. **PIX Dinâmico & Boleto Registrado:** `expires_in` calculado a partir de `DueDate`, multa/juros/desconto nativos, instrução de protesto e PDF em `IFileStorageService` (`receipt_storage_entry_id`).
3. **Split de Pagamentos (`split_rules`) Compliant:**
   - Exigir explicitamente `liable`, `charge_processing_fee` e `charge_remainder_fee` por regra; validar soma exata em **centavos inteiros (`long`)** com atribuição de resíduo ao recebedor principal/plataforma.
   - **Compliance:** `PlatformSplit` com retenção de recursos de terceiros sem split-na-fonte pode caracterizar subadquirência/IP (Lei 12.865/2013); exigir KYC de todo `recipient_id` e validação de inscrição OAB quando `source_context = 'legal'`.
4. **Recorrência + *Dunning*:** retry de cartão falho; **cancelar/invalidar o PIX ou Boleto anterior** antes de emitir nova cobrança alternativa (evita pagamento duplo); respeitar opt-in WhatsApp/e-mail e código de ética da OAB.
5. **Webhooks Hardened & Conciliação *Gross-to-Net*:** HMAC em tempo constante + *timestamp skew* + `GetChargeAsync` *read-back* em liquidações de alto valor; IP allowlist apenas como camada extra (IPs de cloud rotacionam); `payment_events` separado de `bank_transactions` + chave canônica `dedup_key` (EndToEndId/Nosso Número/ChargeId); `settlement_batches` abatendo MDR automaticamente (`tarifa_bancaria`); DLQ com reprocessamento manual.
6. **Batimento Diário D+1 & Estornos:** reconciliar `SUM(bank_transactions)` vs. `LEDGERBAL`/saldo Stone (após confirmar unidade decimal vs. centavos no sandbox); *refunds*/*chargebacks* geram lançamentos inversos (`status = 'estornado'`).

---

## Fase C — Cash-Out / Pagamentos de Saída Seguros (v2)

> [!CAUTION]
> [`IBankProvider`](../../../src/Legal/MelloSilveiraTools.Legal.Integrations/Banking/IBankProvider.cs) permanece **estritamente somente leitura**. Saídas ficam isoladas em `IPayoutProvider`, com **escopos OAuth e certificados mTLS separados** dos de leitura.

1. **Interface `IPayoutProvider`:** `CreatePixPayoutAsync`, `PayBarcodeSlipAsync`, `ScheduleTransferAsync`, `GetPayoutStatusAsync`.
2. **Alçada dupla (*Maker-Checker*):** `financeiro` cria `payout_orders`; `socio`/`admin` distinto aprova — **também exigido para cadastro/edição da *allowlist* de favorecidos (com *cooling-off* de 24 h)**.
3. **MFA Transacional Anti-Replay (Não usar TOTP puro!):**
   - RFC 6238 TOTP (`HMAC(secret, time_step)`) **não vincula o código ao hash da ordem** e permite replay dentro de 30–90 s.
   - **Padrão recomendado:** **FIDO2/WebAuthn** (challenge = SHA-256 canônico de `id|amount|recipient_doc|pix_key_or_barcode|version|company_id`) ou **OCRA (RFC 6287)**. Se TOTP for usado como *fallback*, persistir atomicamente `(user_id, last_used_totp_step)` e validar `payload_hash` sob `SELECT ... FOR UPDATE`.
4. **Travas Financeiras:** `Idempotency-Key` persistido antes da chamada externa (nunca repetir cegamente em timeout — consultar status antes!), lock por `(company_id, date)` contabilizando ordens `executing`/`unknown` no limite diário, e `audit_logs` imutável.

---

## Fase F — Módulo Contábil & Fiscal (`src/Accounting/`)

1. **Plano de Contas (`chart_of_accounts`) & Períodos (`accounting_periods`):**
   - Separar **`reference_date`** (data econômica original) de **`posting_date`** (data de contabilização no período aberto), impedindo que *chargebacks* tardios (até 180 d) ou OFX retroativos travem na DLQ de um período fechado.
2. **Partidas Dobradas Imutáveis (`journal_entries` + `journal_lines`):**
   - Garantir invariante via **`CONSTRAINT TRIGGER ... DEFERRABLE INITIALLY DEFERRED`** no `COMMIT`: `SUM(debit) = SUM(credit)`, `COUNT(*) >= 2`, mesma moeda e período aberto. Correções apenas por estorno inverso.
   - Classificar **`reembolso_custa`** em conta patrimonial de **Adiantamento de Custas a Reembolsar** (nunca receita nem fato gerador de NFS-e).
3. **Motor de Retenções Fiscais Brasileiras (Versionado por Vigência):**
   - Persistir `gross_amount`, `retention_irrf`, `retention_csrf`, `retention_iss`, `retention_inss` e **`net_receivable_amount`** em `financial_transactions` — emitindo a cobrança B2B **já pelo valor líquido** (`net_receivable_amount`)!
   - Regras e gatilhos legais:
     - **IRRF (1,5%, RIR/2018 art. 714):** fato gerador é o *menor* entre pagamento e crédito contábil; dispensa ≤ R$ 10,00 (Lei 9.430/96 art. 67).
     - **CSRF (4,65%: PIS/COFINS/CSLL — Lei 10.833/2003 art. 30):** gatilho em **regime de caixa**; dispensa ≤ R$ 10,00 com **acúmulo mensal por `(issuer_cnpj, payer_cnpj)`** (Lei 13.137/2015).
     - **Simples Nacional:** isento de IRRF/CSRF (IN SRF 459/2004 art. 3º); **PF** não retém; **órgão público** segue IN RFB 1.234/2012 (4,8% IR + 4,65% CSRF).
     - **ISS jurídico (LC 116/2003 item 17.14):** alíquota municipal (ou efetiva do Simples).
     - Estender `ck_financial_reconciliations_adjustment_reason` com `'retencao_fiscal'` e `'estorno'`, e versionar regras por vigência para transição **IBS/CBS (LC 214/2025)**.
4. **NFS-e & Exportação Fiscal:** emissão via `INfseProvider` respeitando fato gerador municipal (competência vs. caixa), DRE/Balancete/Razão e exportação **SPED / Domínio / Alterdata**.

---

## Fase D — Expansão Multibanco & Open Finance BYOK

| Prioridade | Conector | Estratégia recomendada |
| :--- | :--- | :--- |
| **1** | **Banco Inter PJ** | Conector direto `IBankProvider` + `IPaymentProviderV2` (mTLS, PIX/Boleto/extrato gratuito). |
| **2** | **Cora PJ** | Conector direto mTLS focado em PMEs/escritórios com boletos recorrentes. |
| **3** | **Asaas / Efí / BTG Empresas** | Adaptadores adicionais conforme demanda comercial. |
| **4** | **Open Finance Brasil (Leitura)** | Agregador em modo **BYOK** (**Pluggy, Belvo, Klavi ou Tecnospeed**) atrás de `IBankProvider` — **não** virar participante direto do BCB. |

---

## Matriz de Auditoria Técnica & Mitigação de Brechas

| Origem | IDs cobertos | Invariante garantida no plano atualizado |
| :--- | :--- | :--- |
| Reviewer + Engineer | Webhook cross-tenant & *shadowing* | `webhook_token_hash` + `UNIQUE (bank_connection_id, external_event_id)` + proibição de re-resolução de `company_id` + redação em logs + *dual-key* + `processing`/`locked_until`/backoff. |
| Reviewer + Engineer | Workers sob `FORCE RLS` | `list_active_connected_bank_accounts()` + escopo `app.current_company_role` explícito + logging de falhas. |
| Reviewer + Engineer | Concorrência, dupla contagem & `order.paid` | `SELECT ... FOR UPDATE` ordenado, parcialidade **por item**, `payment_events`/`settlement_batches` fora de `bank_transactions`, `charges[0].id`, SHA-256 no OFX e loop de paginação API. |
| Reviewer + Engineer | `partido_mensal`, `credit_card`, `int` overflow | `monthly_amount` separado, `external_subscription_id`, DTO `credit_card` SAQ-A, `Idempotency-Key` no Polly, `long` centavos, cancelar cobrança antiga ao reemitir. |
| Engineer | DbUp & `EnablePackageValidation` | `RunGroupOrder` explícito (nunca alfabético), drop de `receipt_document_id` em `0007`, `IPaymentProviderV2` vs. major `4.0.0`, atualização de `MelloSilveiraTools.csproj` e `AGENTS.md`. |
| Reviewer | Retenções, `reembolso_custa`, Cash-Out & GPL | IRRF/CSRF/ISS/Simples + cobrança líquida B2B, `reembolso_custa` como ativo transitório, `reference_date` vs `posting_date`, trigger `DEFERRABLE` de partidas dobradas, **FIDO2/WebAuthn ou OCRA**, e revisão `<PackageLicenseExpression>` / distribuição WASM. |

### Ordem Sugerida de Execução
1. **Imediato (1–2 semanas):** **Fase E.0** (corrigir os bugs críticos da base da Fase 6) + inscrição no *Stone Partner Hub* + testes de sandbox reais.
2. **Curto prazo (3–6 semanas):** **Fase E** (`src/Finance/`, `RunGroupOrder` no `MigratorEngine`, `0007`, `legal_finance_links`, `portal_invoices_view`, `IPaymentProviderV2`).
3. **Médio prazo (1–2 meses):** **Fase B** (Go-Live Stone *Gross-to-Net*, `split_rules`, *dunning*, DLQ, D+1, estornos/chargebacks).
4. **Médio-longo prazo (2–3 meses):** **Fase F** (`src/Accounting/`, partidas dobradas `DEFERRABLE`, retenções IRRF/CSRF/ISS/Simples e NFS-e).
5. **Longo prazo (v2):** **Fase C** (`IPayoutProvider` com FIDO2/OCRA + *Maker-Checker*) e **Fase D** (Inter PJ, Cora PJ e Open Finance BYOK).
