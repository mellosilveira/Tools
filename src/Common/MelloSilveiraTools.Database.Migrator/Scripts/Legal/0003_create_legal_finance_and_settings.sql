-- ============================================================================
-- Migration: 0003_create_legal_finance_and_settings.sql
-- Context: Legal
-- Description: Creates fee agreements, financial transactions (no Fase 6
--              charge gateway columns), time entries (linked to optional
--              financial_transaction_id), user access levels, AI provider
--              configs (encrypted API key), and integration settings.
-- Database Target: PostgreSQL ONLY (Current application design supports PostgreSQL exclusively).
-- ============================================================================

-- 1. Fee Agreements (FeeAgreement.jsonc)
CREATE TABLE IF NOT EXISTS fee_agreements (
    id BIGSERIAL PRIMARY KEY,
    creation_timestamp TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    company_id BIGINT NOT NULL REFERENCES companies (id) ON DELETE CASCADE,
    client_id BIGINT NOT NULL REFERENCES clients (id) ON DELETE RESTRICT,
    case_id BIGINT NULL REFERENCES legal_cases (id) ON DELETE SET NULL,
    title TEXT NOT NULL,
    billing_model TEXT NOT NULL DEFAULT 'fixo_parcelado',
    total_value NUMERIC(18,2) NOT NULL,
    success_fee_percent NUMERIC(18,2) NULL,
    hourly_rate NUMERIC(18,2) NULL,
    installments_count INTEGER NOT NULL DEFAULT 1,
    first_due_date DATE NULL,
    status TEXT NOT NULL DEFAULT 'ativo',
    contract_document_id BIGINT NULL REFERENCES contract_documents (id) ON DELETE SET NULL,
    notes TEXT NULL,
    is_deleted BOOLEAN NOT NULL DEFAULT FALSE,
    deleted_at TIMESTAMPTZ NULL,
    CONSTRAINT ck_fee_agreements_billing_model CHECK (
        billing_model IN ('fixo_parcelado', 'partido_mensal', 'exito_quota_litis', 'hora_timesheet', 'hibrido')
    ),
    CONSTRAINT ck_fee_agreements_status CHECK (
        status IN ('ativo', 'quitado', 'inadimplente', 'encerrado')
    ),
    CONSTRAINT ck_fee_agreements_installments_positive CHECK (installments_count >= 1)
);

CREATE INDEX IF NOT EXISTS ix_fee_agreements_company_status
    ON fee_agreements (company_id, is_deleted, status);
CREATE INDEX IF NOT EXISTS ix_fee_agreements_client
    ON fee_agreements (company_id, client_id)
    WHERE is_deleted = FALSE;
CREATE INDEX IF NOT EXISTS ix_fee_agreements_case
    ON fee_agreements (company_id, case_id)
    WHERE case_id IS NOT NULL AND is_deleted = FALSE;

-- 2. Financial Transactions (FinancialTransaction.jsonc)
CREATE TABLE IF NOT EXISTS financial_transactions (
    id BIGSERIAL PRIMARY KEY,
    creation_timestamp TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    company_id BIGINT NOT NULL REFERENCES companies (id) ON DELETE CASCADE,
    client_id BIGINT NULL REFERENCES clients (id) ON DELETE SET NULL,
    case_id BIGINT NULL REFERENCES legal_cases (id) ON DELETE SET NULL,
    fee_agreement_id BIGINT NULL REFERENCES fee_agreements (id) ON DELETE SET NULL,
    transaction_type TEXT NOT NULL,
    category TEXT NULL,
    description TEXT NOT NULL,
    amount NUMERIC(18,2) NOT NULL,
    due_date DATE NULL,
    paid_at TIMESTAMPTZ NULL,
    payment_method TEXT NULL,
    status TEXT NOT NULL DEFAULT 'pendente',
    is_reimbursable BOOLEAN NOT NULL DEFAULT FALSE,
    receipt_document_id BIGINT NULL REFERENCES documents (id) ON DELETE SET NULL,
    receipt_storage_entry_id BIGINT NULL REFERENCES storage_entry_metadata (id) ON DELETE SET NULL,
    created_by_user_id BIGINT NULL REFERENCES users (id) ON DELETE SET NULL,
    is_deleted BOOLEAN NOT NULL DEFAULT FALSE,
    deleted_at TIMESTAMPTZ NULL,
    CONSTRAINT ck_financial_transactions_type CHECK (
        transaction_type IN (
            'receita_honorario',
            'receita_exito',
            'receita_sucumbencia',
            'reembolso_custa',
            'despesa_custa_processual',
            'despesa_operacional'
        )
    ),
    CONSTRAINT ck_financial_transactions_payment_method CHECK (
        payment_method IS NULL OR payment_method IN ('pix', 'boleto', 'transferencia', 'cartao', 'dinheiro', 'outro')
    ),
    CONSTRAINT ck_financial_transactions_status CHECK (
        status IN ('pendente', 'pago', 'atrasado', 'cancelado')
    )
);

CREATE INDEX IF NOT EXISTS ix_financial_transactions_company_status_due
    ON financial_transactions (company_id, is_deleted, status, due_date);
CREATE INDEX IF NOT EXISTS ix_financial_transactions_client
    ON financial_transactions (company_id, client_id)
    WHERE client_id IS NOT NULL AND is_deleted = FALSE;
CREATE INDEX IF NOT EXISTS ix_financial_transactions_case
    ON financial_transactions (company_id, case_id)
    WHERE case_id IS NOT NULL AND is_deleted = FALSE;
CREATE INDEX IF NOT EXISTS ix_financial_transactions_fee_agreement
    ON financial_transactions (company_id, fee_agreement_id)
    WHERE fee_agreement_id IS NOT NULL AND is_deleted = FALSE;

-- 3. Time Entries / Timesheet (TimeEntry.jsonc)
CREATE TABLE IF NOT EXISTS time_entries (
    id BIGSERIAL PRIMARY KEY,
    creation_timestamp TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    company_id BIGINT NOT NULL REFERENCES companies (id) ON DELETE CASCADE,
    case_id BIGINT NOT NULL REFERENCES legal_cases (id) ON DELETE RESTRICT,
    client_id BIGINT NULL REFERENCES clients (id) ON DELETE SET NULL,
    user_id BIGINT NOT NULL REFERENCES users (id) ON DELETE RESTRICT,
    financial_transaction_id BIGINT NULL REFERENCES financial_transactions (id) ON DELETE SET NULL,
    entry_date DATE NOT NULL,
    duration_minutes INTEGER NOT NULL,
    hours NUMERIC(18,2) NOT NULL,
    description TEXT NULL,
    is_billable BOOLEAN NOT NULL DEFAULT TRUE,
    hourly_rate NUMERIC(18,2) NULL,
    calculated_amount NUMERIC(18,2) NULL,
    billing_status TEXT NOT NULL DEFAULT 'nao_faturado',
    is_deleted BOOLEAN NOT NULL DEFAULT FALSE,
    deleted_at TIMESTAMPTZ NULL,
    CONSTRAINT ck_time_entries_duration_non_negative CHECK (duration_minutes >= 0),
    CONSTRAINT ck_time_entries_hours_non_negative CHECK (hours >= 0),
    CONSTRAINT ck_time_entries_billing_status CHECK (
        billing_status IN ('nao_faturado', 'faturado', 'nao_cobravel')
    )
);

CREATE INDEX IF NOT EXISTS ix_time_entries_company_date
    ON time_entries (company_id, is_deleted, entry_date DESC);
CREATE INDEX IF NOT EXISTS ix_time_entries_case_billing
    ON time_entries (company_id, case_id, billing_status)
    WHERE is_deleted = FALSE;
CREATE INDEX IF NOT EXISTS ix_time_entries_user_date
    ON time_entries (company_id, user_id, entry_date DESC)
    WHERE is_deleted = FALSE;
CREATE INDEX IF NOT EXISTS ix_time_entries_financial_transaction
    ON time_entries (financial_transaction_id)
    WHERE financial_transaction_id IS NOT NULL;

-- 4. User Access Levels (UserAccessLevel.jsonc)
-- JSON columns: access_levels_json (JSON array of confidentiality strings)
CREATE TABLE IF NOT EXISTS user_access_levels (
    id BIGSERIAL PRIMARY KEY,
    creation_timestamp TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    company_id BIGINT NOT NULL REFERENCES companies (id) ON DELETE CASCADE,
    user_id BIGINT NOT NULL REFERENCES users (id) ON DELETE CASCADE,
    access_levels_json TEXT NOT NULL,
    granted_by_user_id BIGINT NULL REFERENCES users (id) ON DELETE SET NULL,
    notes TEXT NULL,
    CONSTRAINT uq_user_access_levels_company_user UNIQUE (company_id, user_id)
);

CREATE INDEX IF NOT EXISTS ix_user_access_levels_company
    ON user_access_levels (company_id);

-- 5. AI Provider Configs / BYOK (AiProviderConfig.jsonc)
CREATE TABLE IF NOT EXISTS ai_provider_configs (
    id BIGSERIAL PRIMARY KEY,
    creation_timestamp TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    company_id BIGINT NOT NULL REFERENCES companies (id) ON DELETE CASCADE,
    provider TEXT NOT NULL,
    model_name TEXT NOT NULL,
    api_key_encrypted TEXT NULL,
    api_key_last4 TEXT NULL,
    custom_base_url TEXT NULL,
    max_allowed_confidentiality TEXT NOT NULL DEFAULT 'confidencial',
    mask_pii_before_send BOOLEAN NOT NULL DEFAULT TRUE,
    active BOOLEAN NOT NULL DEFAULT TRUE,
    updated_at TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    updated_by_user_id BIGINT NULL REFERENCES users (id) ON DELETE SET NULL,
    CONSTRAINT ck_ai_provider_configs_provider CHECK (
        provider IN ('gemini', 'groq', 'openrouter', 'openai', 'anthropic', 'custom_openai_compatible')
    ),
    CONSTRAINT ck_ai_provider_configs_max_confidentiality CHECK (
        max_allowed_confidentiality IN ('público', 'interno', 'confidencial', 'restrito')
    )
);

CREATE UNIQUE INDEX IF NOT EXISTS ux_ai_provider_configs_company_provider
    ON ai_provider_configs (company_id, provider);

-- 6. Integration Settings (IntegrationSetting.jsonc)
CREATE TABLE IF NOT EXISTS integration_settings (
    id BIGSERIAL PRIMARY KEY,
    creation_timestamp TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    company_id BIGINT NOT NULL UNIQUE REFERENCES companies (id) ON DELETE CASCADE,
    datajud_api_key_encrypted TEXT NULL,
    updated_at TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    updated_by_user_id BIGINT NULL REFERENCES users (id) ON DELETE SET NULL
);
