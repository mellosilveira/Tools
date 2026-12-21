-- ============================================================================
-- Migration: 0006_create_banking_and_reconciliation.sql
-- Context: Legal
-- Description: Fase 6 — Conciliação Bancária Real & Estratégia Stone.
--              Adds charge metadata columns to financial_transactions and
--              creates bank_accounts, bank_connections, bank_transactions,
--              financial_reconciliations, and webhook_events (idempotent Inbox)
--              with SECURITY DEFINER ingestion helper, tools_app GRANTs, and
--              ENABLE + FORCE Row-Level Security blocking ClientPortal.
-- Database Target: PostgreSQL ONLY (Current application design supports PostgreSQL exclusively).
-- ============================================================================

-- 1. Alter financial_transactions (nullable payment/charge metadata)
ALTER TABLE financial_transactions
    ADD COLUMN IF NOT EXISTS external_charge_id TEXT NULL,
    ADD COLUMN IF NOT EXISTS payment_provider TEXT NULL,
    ADD COLUMN IF NOT EXISTS payment_link_url TEXT NULL,
    ADD COLUMN IF NOT EXISTS pix_qr_code TEXT NULL,
    ADD COLUMN IF NOT EXISTS pix_copy_paste TEXT NULL,
    ADD COLUMN IF NOT EXISTS boleto_barcode TEXT NULL,
    ADD COLUMN IF NOT EXISTS boleto_url TEXT NULL;

CREATE INDEX IF NOT EXISTS ix_financial_transactions_company_external_charge
    ON financial_transactions (company_id, external_charge_id)
    WHERE external_charge_id IS NOT NULL;

-- 2. Bank Accounts (logical tenant bank accounts; soft delete enabled)
CREATE TABLE IF NOT EXISTS bank_accounts (
    id BIGSERIAL PRIMARY KEY,
    creation_timestamp TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    company_id BIGINT NOT NULL REFERENCES companies (id) ON DELETE CASCADE,
    institution_name TEXT NOT NULL,
    provider TEXT NOT NULL,
    external_account_id TEXT NULL,
    account_label TEXT NOT NULL,
    current_balance NUMERIC(18,2) NOT NULL DEFAULT 0,
    sync_cursor TEXT NULL,
    last_synced_at TIMESTAMPTZ NULL,
    is_active BOOLEAN NOT NULL DEFAULT TRUE,
    is_deleted BOOLEAN NOT NULL DEFAULT FALSE,
    deleted_at TIMESTAMPTZ NULL,
    CONSTRAINT ck_bank_accounts_provider CHECK (
        provider IN ('ofx', 'stone', 'open_finance', 'manual')
    )
);

CREATE INDEX IF NOT EXISTS ix_bank_accounts_company_active
    ON bank_accounts (company_id, is_deleted, is_active);

CREATE INDEX IF NOT EXISTS ix_bank_accounts_company_provider_external
    ON bank_accounts (company_id, provider, external_account_id)
    WHERE external_account_id IS NOT NULL AND is_deleted = FALSE;

-- 3. Bank Connections (encrypted credentials & certificate references)
CREATE TABLE IF NOT EXISTS bank_connections (
    id BIGSERIAL PRIMARY KEY,
    creation_timestamp TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    company_id BIGINT NOT NULL REFERENCES companies (id) ON DELETE CASCADE,
    bank_account_id BIGINT NOT NULL UNIQUE REFERENCES bank_accounts (id) ON DELETE CASCADE,
    provider TEXT NOT NULL,
    credentials_encrypted TEXT NOT NULL,
    certificate_reference_encrypted TEXT NULL,
    status TEXT NOT NULL DEFAULT 'active',
    last_error TEXT NULL,
    updated_at TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    CONSTRAINT ck_bank_connections_status CHECK (
        status IN ('active', 'error', 'disconnected')
    )
);

CREATE INDEX IF NOT EXISTS ix_bank_connections_company
    ON bank_connections (company_id);

-- 4. Bank Transactions (immutable append-only bank statement lines)
CREATE TABLE IF NOT EXISTS bank_transactions (
    id BIGSERIAL PRIMARY KEY,
    creation_timestamp TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    company_id BIGINT NOT NULL REFERENCES companies (id) ON DELETE CASCADE,
    bank_account_id BIGINT NOT NULL REFERENCES bank_accounts (id) ON DELETE CASCADE,
    external_transaction_id TEXT NOT NULL,
    occurred_at TIMESTAMPTZ NOT NULL,
    amount NUMERIC(18,2) NOT NULL,
    direction TEXT NOT NULL,
    payment_rail TEXT NULL,
    counterparty_name TEXT NULL,
    counterparty_document TEXT NULL,
    description TEXT NULL,
    external_charge_id TEXT NULL,
    raw_payload_json TEXT NULL,
    reconciliation_status TEXT NOT NULL DEFAULT 'pending',
    CONSTRAINT uq_bank_transactions_account_external UNIQUE (bank_account_id, external_transaction_id),
    CONSTRAINT ck_bank_transactions_direction CHECK (
        direction IN ('credit', 'debit')
    ),
    CONSTRAINT ck_bank_transactions_payment_rail CHECK (
        payment_rail IS NULL OR payment_rail IN ('pix', 'ted', 'doc', 'boleto', 'card', 'internal', 'ofx', 'other')
    ),
    CONSTRAINT ck_bank_transactions_reconciliation_status CHECK (
        reconciliation_status IN ('pending', 'reconciled', 'ignored', 'partial')
    )
);

CREATE INDEX IF NOT EXISTS ix_bank_transactions_company_reconciliation_lookup
    ON bank_transactions (company_id, reconciliation_status, occurred_at DESC, amount);

CREATE INDEX IF NOT EXISTS ix_bank_transactions_company_external_charge
    ON bank_transactions (company_id, external_charge_id)
    WHERE external_charge_id IS NOT NULL;

-- 5. Financial Reconciliations (N:M between bank_transactions and financial_transactions)
CREATE TABLE IF NOT EXISTS financial_reconciliations (
    id BIGSERIAL PRIMARY KEY,
    creation_timestamp TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    company_id BIGINT NOT NULL REFERENCES companies (id) ON DELETE CASCADE,
    bank_transaction_id BIGINT NOT NULL REFERENCES bank_transactions (id) ON DELETE CASCADE,
    financial_transaction_id BIGINT NOT NULL REFERENCES financial_transactions (id) ON DELETE CASCADE,
    allocated_amount NUMERIC(18,2) NOT NULL,
    adjustment_amount NUMERIC(18,2) NOT NULL DEFAULT 0,
    adjustment_reason TEXT NULL,
    match_type TEXT NOT NULL,
    reconciled_by_user_id BIGINT NULL REFERENCES users (id) ON DELETE SET NULL,
    reconciled_at TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    CONSTRAINT ck_financial_reconciliations_allocated_positive CHECK (allocated_amount > 0),
    CONSTRAINT ck_financial_reconciliations_adjustment_reason CHECK (
        adjustment_reason IS NULL OR adjustment_reason IN ('juros_multa', 'tarifa_bancaria', 'desconto', 'pagamento_parcial')
    ),
    CONSTRAINT ck_financial_reconciliations_match_type CHECK (
        match_type IN ('auto', 'manual')
    )
);

CREATE INDEX IF NOT EXISTS ix_financial_reconciliations_bank_transaction
    ON financial_reconciliations (bank_transaction_id);

CREATE INDEX IF NOT EXISTS ix_financial_reconciliations_financial_transaction
    ON financial_reconciliations (financial_transaction_id);

-- 6. Webhook Events (idempotent Inbox pattern)
CREATE TABLE IF NOT EXISTS webhook_events (
    id BIGSERIAL PRIMARY KEY,
    creation_timestamp TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    company_id BIGINT NULL REFERENCES companies (id) ON DELETE SET NULL,
    provider TEXT NOT NULL,
    external_event_id TEXT NOT NULL,
    event_type TEXT NOT NULL,
    signature_header TEXT NULL,
    payload_json TEXT NOT NULL,
    status TEXT NOT NULL DEFAULT 'pending',
    attempts INTEGER NOT NULL DEFAULT 0,
    last_error TEXT NULL,
    received_at TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    processed_at TIMESTAMPTZ NULL,
    CONSTRAINT uq_webhook_events_provider_external UNIQUE (provider, external_event_id),
    CONSTRAINT ck_webhook_events_status CHECK (
        status IN ('pending', 'processed', 'failed')
    ),
    CONSTRAINT ck_webhook_events_attempts_non_negative CHECK (attempts >= 0)
);

CREATE INDEX IF NOT EXISTS ix_webhook_events_pending_received
    ON webhook_events (status, received_at)
    WHERE status = 'pending';

-- 7. SECURITY DEFINER webhook inbox & lookup helpers (bypass FORCE RLS safely)
CREATE OR REPLACE FUNCTION public.enqueue_webhook_event(
    p_provider TEXT,
    p_external_event_id TEXT,
    p_event_type TEXT,
    p_signature_header TEXT,
    p_payload_json TEXT,
    p_received_at TIMESTAMPTZ
)
RETURNS TABLE (event_id BIGINT, inserted BOOLEAN)
LANGUAGE plpgsql
SECURITY DEFINER
SET search_path = public
AS $$
DECLARE
    v_provider TEXT;
    v_external_event_id TEXT;
    v_event_type TEXT;
    v_event_id BIGINT;
BEGIN
    v_provider := NULLIF(BTRIM(p_provider), '');
    v_external_event_id := NULLIF(BTRIM(p_external_event_id), '');
    v_event_type := NULLIF(BTRIM(p_event_type), '');

    IF v_provider IS NULL THEN
        RAISE EXCEPTION 'Webhook provider is required.' USING ERRCODE = '22023';
    END IF;

    IF v_external_event_id IS NULL THEN
        RAISE EXCEPTION 'Webhook external_event_id is required.' USING ERRCODE = '22023';
    END IF;

    IF v_event_type IS NULL THEN
        RAISE EXCEPTION 'Webhook event_type is required.' USING ERRCODE = '22023';
    END IF;

    IF p_payload_json IS NULL OR BTRIM(p_payload_json) = '' THEN
        RAISE EXCEPTION 'Webhook payload_json is required.' USING ERRCODE = '22023';
    END IF;

    INSERT INTO public.webhook_events (
        company_id,
        provider,
        external_event_id,
        event_type,
        signature_header,
        payload_json,
        status,
        attempts,
        received_at
    )
    VALUES (
        NULL,
        v_provider,
        v_external_event_id,
        v_event_type,
        p_signature_header,
        p_payload_json,
        'pending',
        0,
        COALESCE(p_received_at, NOW())
    )
    ON CONFLICT (provider, external_event_id) DO NOTHING
    RETURNING id INTO v_event_id;

    IF v_event_id IS NOT NULL THEN
        RETURN QUERY SELECT v_event_id, TRUE;
        RETURN;
    END IF;

    SELECT we.id
    INTO v_event_id
    FROM public.webhook_events we
    WHERE we.provider = v_provider
      AND we.external_event_id = v_external_event_id;

    RETURN QUERY SELECT v_event_id, FALSE;
END;
$$;

REVOKE ALL ON FUNCTION public.enqueue_webhook_event(TEXT, TEXT, TEXT, TEXT, TEXT, TIMESTAMPTZ) FROM PUBLIC;
GRANT EXECUTE ON FUNCTION public.enqueue_webhook_event(TEXT, TEXT, TEXT, TEXT, TEXT, TIMESTAMPTZ) TO tools_app;

CREATE OR REPLACE FUNCTION public.resolve_company_id_by_external_charge(
    p_external_charge_id TEXT
)
RETURNS BIGINT
LANGUAGE plpgsql
STABLE
SECURITY DEFINER
SET search_path = public
AS $$
DECLARE
    v_charge_id TEXT;
    v_company_id BIGINT;
BEGIN
    v_charge_id := NULLIF(BTRIM(p_external_charge_id), '');
    IF v_charge_id IS NULL THEN
        RETURN NULL;
    END IF;

    SELECT ft.company_id
    INTO v_company_id
    FROM public.financial_transactions ft
    WHERE ft.external_charge_id = v_charge_id
      AND ft.is_deleted = FALSE
    LIMIT 1;

    RETURN v_company_id;
END;
$$;

REVOKE ALL ON FUNCTION public.resolve_company_id_by_external_charge(TEXT) FROM PUBLIC;
GRANT EXECUTE ON FUNCTION public.resolve_company_id_by_external_charge(TEXT) TO tools_app;

CREATE OR REPLACE FUNCTION public.claim_pending_webhook_events(
    p_limit INT
)
RETURNS TABLE (
    id BIGINT,
    company_id BIGINT,
    provider TEXT,
    external_event_id TEXT,
    event_type TEXT,
    signature_header TEXT,
    payload_json TEXT,
    attempts INT,
    received_at TIMESTAMPTZ
)
LANGUAGE plpgsql
SECURITY DEFINER
SET search_path = public
AS $$
DECLARE
    v_limit INT;
BEGIN
    v_limit := LEAST(GREATEST(COALESCE(p_limit, 50), 1), 200);

    RETURN QUERY
    WITH claimed AS (
        SELECT we.id
        FROM public.webhook_events we
        WHERE we.status = 'pending'
        ORDER BY we.received_at ASC
        LIMIT v_limit
        FOR UPDATE SKIP LOCKED
    )
    UPDATE public.webhook_events we
    SET attempts = we.attempts + 1
    FROM claimed
    WHERE we.id = claimed.id
    RETURNING
        we.id,
        we.company_id,
        we.provider,
        we.external_event_id,
        we.event_type,
        we.signature_header,
        we.payload_json,
        we.attempts,
        we.received_at;
END;
$$;

REVOKE ALL ON FUNCTION public.claim_pending_webhook_events(INT) FROM PUBLIC;
GRANT EXECUTE ON FUNCTION public.claim_pending_webhook_events(INT) TO tools_app;

CREATE OR REPLACE FUNCTION public.complete_webhook_event(
    p_event_id BIGINT,
    p_company_id BIGINT,
    p_status TEXT,
    p_last_error TEXT,
    p_processed_at TIMESTAMPTZ
)
RETURNS VOID
LANGUAGE plpgsql
SECURITY DEFINER
SET search_path = public
AS $$
DECLARE
    v_status TEXT;
BEGIN
    IF p_event_id IS NULL THEN
        RAISE EXCEPTION 'Webhook event id is required.' USING ERRCODE = '22023';
    END IF;

    v_status := NULLIF(BTRIM(p_status), '');
    IF v_status IS NULL OR v_status NOT IN ('pending', 'processed', 'failed') THEN
        RAISE EXCEPTION 'Invalid webhook status: %.', p_status USING ERRCODE = '22023';
    END IF;

    UPDATE public.webhook_events we
    SET company_id = COALESCE(p_company_id, we.company_id),
        status = v_status,
        last_error = p_last_error,
        processed_at = CASE
            WHEN v_status = 'processed' THEN COALESCE(p_processed_at, NOW())
            ELSE p_processed_at
        END
    WHERE we.id = p_event_id;
END;
$$;

REVOKE ALL ON FUNCTION public.complete_webhook_event(BIGINT, BIGINT, TEXT, TEXT, TIMESTAMPTZ) FROM PUBLIC;
GRANT EXECUTE ON FUNCTION public.complete_webhook_event(BIGINT, BIGINT, TEXT, TEXT, TIMESTAMPTZ) TO tools_app;

-- 7b. Append-only immutability trigger on bank_transactions (only reconciliation_status may change)
CREATE OR REPLACE FUNCTION public.enforce_bank_transactions_immutability()
RETURNS TRIGGER
LANGUAGE plpgsql
AS $$
BEGIN
    IF NEW.company_id IS DISTINCT FROM OLD.company_id
       OR NEW.bank_account_id IS DISTINCT FROM OLD.bank_account_id
       OR NEW.external_transaction_id IS DISTINCT FROM OLD.external_transaction_id
       OR NEW.occurred_at IS DISTINCT FROM OLD.occurred_at
       OR NEW.amount IS DISTINCT FROM OLD.amount
       OR NEW.direction IS DISTINCT FROM OLD.direction
       OR NEW.payment_rail IS DISTINCT FROM OLD.payment_rail
       OR NEW.counterparty_name IS DISTINCT FROM OLD.counterparty_name
       OR NEW.counterparty_document IS DISTINCT FROM OLD.counterparty_document
       OR NEW.description IS DISTINCT FROM OLD.description
       OR NEW.external_charge_id IS DISTINCT FROM OLD.external_charge_id
       OR NEW.raw_payload_json IS DISTINCT FROM OLD.raw_payload_json THEN
        RAISE EXCEPTION 'bank_transactions rows are immutable; only reconciliation_status may be updated.'
            USING ERRCODE = 'restrict_violation';
    END IF;

    RETURN NEW;
END;
$$;

DROP TRIGGER IF EXISTS trg_bank_transactions_immutable ON public.bank_transactions;
CREATE TRIGGER trg_bank_transactions_immutable
    BEFORE UPDATE ON public.bank_transactions
    FOR EACH ROW
    EXECUTE FUNCTION public.enforce_bank_transactions_immutability();

-- 8. Grants to tools_app (5 new tables + sequences; bank_transactions is append-only)
GRANT SELECT, INSERT, UPDATE, DELETE ON TABLE
    bank_accounts,
    bank_connections,
    financial_reconciliations,
    webhook_events
TO tools_app;

GRANT SELECT, INSERT, UPDATE ON TABLE
    bank_transactions
TO tools_app;

REVOKE DELETE ON TABLE bank_transactions FROM tools_app;

GRANT USAGE, SELECT ON SEQUENCE
    bank_accounts_id_seq,
    bank_connections_id_seq,
    bank_transactions_id_seq,
    financial_reconciliations_id_seq,
    webhook_events_id_seq
TO tools_app;

-- 9. Enable + FORCE ROW LEVEL SECURITY on all 5 new tables
ALTER TABLE bank_accounts ENABLE ROW LEVEL SECURITY;
ALTER TABLE bank_accounts FORCE ROW LEVEL SECURITY;
ALTER TABLE bank_connections ENABLE ROW LEVEL SECURITY;
ALTER TABLE bank_connections FORCE ROW LEVEL SECURITY;
ALTER TABLE bank_transactions ENABLE ROW LEVEL SECURITY;
ALTER TABLE bank_transactions FORCE ROW LEVEL SECURITY;
ALTER TABLE financial_reconciliations ENABLE ROW LEVEL SECURITY;
ALTER TABLE financial_reconciliations FORCE ROW LEVEL SECURITY;
ALTER TABLE webhook_events ENABLE ROW LEVEL SECURITY;
ALTER TABLE webhook_events FORCE ROW LEVEL SECURITY;

-- ============================================================================
-- 10. Multi-tenant RLS policies (ClientPortal 'cliente' strictly blocked)
-- ============================================================================

-- bank_accounts (admin/socio/financeiro read & mutate; admin/socio delete; blocked for ClientPortal)
DROP POLICY IF EXISTS bank_accounts_select ON bank_accounts;
CREATE POLICY bank_accounts_select ON bank_accounts FOR SELECT USING (
    (SELECT public.current_app_is_superuser())
    OR (
        company_id = (SELECT public.current_app_company_id())
        AND (SELECT public.current_app_company_role()) IN ('admin', 'socio', 'financeiro')
    )
);
DROP POLICY IF EXISTS bank_accounts_insert ON bank_accounts;
CREATE POLICY bank_accounts_insert ON bank_accounts FOR INSERT WITH CHECK (
    (SELECT public.current_app_is_superuser())
    OR (
        company_id = (SELECT public.current_app_company_id())
        AND (SELECT public.current_app_company_role()) IN ('admin', 'socio', 'financeiro')
    )
);
DROP POLICY IF EXISTS bank_accounts_update ON bank_accounts;
CREATE POLICY bank_accounts_update ON bank_accounts FOR UPDATE
    USING (
        (SELECT public.current_app_is_superuser())
        OR (
            company_id = (SELECT public.current_app_company_id())
            AND (SELECT public.current_app_company_role()) IN ('admin', 'socio', 'financeiro')
        )
    )
    WITH CHECK (
        (SELECT public.current_app_is_superuser())
        OR (
            company_id = (SELECT public.current_app_company_id())
            AND (SELECT public.current_app_company_role()) IN ('admin', 'socio', 'financeiro')
        )
    );
DROP POLICY IF EXISTS bank_accounts_delete ON bank_accounts;
CREATE POLICY bank_accounts_delete ON bank_accounts FOR DELETE USING (
    (SELECT public.current_app_is_superuser())
    OR (company_id = (SELECT public.current_app_company_id()) AND (SELECT public.current_app_is_company_admin()))
);

-- bank_connections (encrypted credentials: admin/socio only; blocked for ClientPortal)
DROP POLICY IF EXISTS bank_connections_select ON bank_connections;
CREATE POLICY bank_connections_select ON bank_connections FOR SELECT USING (
    (SELECT public.current_app_is_superuser())
    OR (company_id = (SELECT public.current_app_company_id()) AND (SELECT public.current_app_is_company_admin()))
);
DROP POLICY IF EXISTS bank_connections_insert ON bank_connections;
CREATE POLICY bank_connections_insert ON bank_connections FOR INSERT WITH CHECK (
    (SELECT public.current_app_is_superuser())
    OR (company_id = (SELECT public.current_app_company_id()) AND (SELECT public.current_app_is_company_admin()))
);
DROP POLICY IF EXISTS bank_connections_update ON bank_connections;
CREATE POLICY bank_connections_update ON bank_connections FOR UPDATE
    USING ((SELECT public.current_app_is_superuser()) OR (company_id = (SELECT public.current_app_company_id()) AND (SELECT public.current_app_is_company_admin())))
    WITH CHECK ((SELECT public.current_app_is_superuser()) OR (company_id = (SELECT public.current_app_company_id()) AND (SELECT public.current_app_is_company_admin())));
DROP POLICY IF EXISTS bank_connections_delete ON bank_connections;
CREATE POLICY bank_connections_delete ON bank_connections FOR DELETE USING (
    (SELECT public.current_app_is_superuser())
    OR (company_id = (SELECT public.current_app_company_id()) AND (SELECT public.current_app_is_company_admin()))
);

-- bank_transactions (admin/socio/financeiro read, insert & status update; DELETE revoked from tools_app — cascade/owner only; blocked for ClientPortal)
DROP POLICY IF EXISTS bank_transactions_select ON bank_transactions;
CREATE POLICY bank_transactions_select ON bank_transactions FOR SELECT USING (
    (SELECT public.current_app_is_superuser())
    OR (
        company_id = (SELECT public.current_app_company_id())
        AND (SELECT public.current_app_company_role()) IN ('admin', 'socio', 'financeiro')
    )
);
DROP POLICY IF EXISTS bank_transactions_insert ON bank_transactions;
CREATE POLICY bank_transactions_insert ON bank_transactions FOR INSERT WITH CHECK (
    (SELECT public.current_app_is_superuser())
    OR (
        company_id = (SELECT public.current_app_company_id())
        AND (SELECT public.current_app_company_role()) IN ('admin', 'socio', 'financeiro')
    )
);
DROP POLICY IF EXISTS bank_transactions_update ON bank_transactions;
CREATE POLICY bank_transactions_update ON bank_transactions FOR UPDATE
    USING (
        (SELECT public.current_app_is_superuser())
        OR (
            company_id = (SELECT public.current_app_company_id())
            AND (SELECT public.current_app_company_role()) IN ('admin', 'socio', 'financeiro')
        )
    )
    WITH CHECK (
        (SELECT public.current_app_is_superuser())
        OR (
            company_id = (SELECT public.current_app_company_id())
            AND (SELECT public.current_app_company_role()) IN ('admin', 'socio', 'financeiro')
        )
    );
DROP POLICY IF EXISTS bank_transactions_delete ON bank_transactions;
CREATE POLICY bank_transactions_delete ON bank_transactions FOR DELETE USING (
    (SELECT public.current_app_is_superuser())
    OR (company_id = (SELECT public.current_app_company_id()) AND (SELECT public.current_app_is_company_admin()))
);

-- financial_reconciliations (admin/socio/financeiro full access; blocked for ClientPortal)
DROP POLICY IF EXISTS financial_reconciliations_select ON financial_reconciliations;
CREATE POLICY financial_reconciliations_select ON financial_reconciliations FOR SELECT USING (
    (SELECT public.current_app_is_superuser())
    OR (
        company_id = (SELECT public.current_app_company_id())
        AND (SELECT public.current_app_company_role()) IN ('admin', 'socio', 'financeiro')
    )
);
DROP POLICY IF EXISTS financial_reconciliations_insert ON financial_reconciliations;
CREATE POLICY financial_reconciliations_insert ON financial_reconciliations FOR INSERT WITH CHECK (
    (SELECT public.current_app_is_superuser())
    OR (
        company_id = (SELECT public.current_app_company_id())
        AND (SELECT public.current_app_company_role()) IN ('admin', 'socio', 'financeiro')
    )
);
DROP POLICY IF EXISTS financial_reconciliations_update ON financial_reconciliations;
CREATE POLICY financial_reconciliations_update ON financial_reconciliations FOR UPDATE
    USING (
        (SELECT public.current_app_is_superuser())
        OR (
            company_id = (SELECT public.current_app_company_id())
            AND (SELECT public.current_app_company_role()) IN ('admin', 'socio', 'financeiro')
        )
    )
    WITH CHECK (
        (SELECT public.current_app_is_superuser())
        OR (
            company_id = (SELECT public.current_app_company_id())
            AND (SELECT public.current_app_company_role()) IN ('admin', 'socio', 'financeiro')
        )
    );
DROP POLICY IF EXISTS financial_reconciliations_delete ON financial_reconciliations;
CREATE POLICY financial_reconciliations_delete ON financial_reconciliations FOR DELETE USING (
    (SELECT public.current_app_is_superuser())
    OR (
        company_id = (SELECT public.current_app_company_id())
        AND (SELECT public.current_app_company_role()) IN ('admin', 'socio', 'financeiro')
    )
);

-- webhook_events (admin/socio/financeiro tenant rows; anonymous ingestion via SECURITY DEFINER enqueue_webhook_event; blocked for ClientPortal)
DROP POLICY IF EXISTS webhook_events_select ON webhook_events;
CREATE POLICY webhook_events_select ON webhook_events FOR SELECT USING (
    (SELECT public.current_app_is_superuser())
    OR (
        company_id = (SELECT public.current_app_company_id())
        AND (SELECT public.current_app_company_role()) IN ('admin', 'socio', 'financeiro')
    )
);
DROP POLICY IF EXISTS webhook_events_insert ON webhook_events;
CREATE POLICY webhook_events_insert ON webhook_events FOR INSERT WITH CHECK (
    (SELECT public.current_app_is_superuser())
    OR (
        company_id = (SELECT public.current_app_company_id())
        AND (SELECT public.current_app_company_role()) IN ('admin', 'socio', 'financeiro')
    )
);
DROP POLICY IF EXISTS webhook_events_update ON webhook_events;
CREATE POLICY webhook_events_update ON webhook_events FOR UPDATE
    USING (
        (SELECT public.current_app_is_superuser())
        OR (
            company_id = (SELECT public.current_app_company_id())
            AND (SELECT public.current_app_company_role()) IN ('admin', 'socio', 'financeiro')
        )
    )
    WITH CHECK (
        (SELECT public.current_app_is_superuser())
        OR (
            company_id = (SELECT public.current_app_company_id())
            AND (SELECT public.current_app_company_role()) IN ('admin', 'socio', 'financeiro')
        )
    );
DROP POLICY IF EXISTS webhook_events_delete ON webhook_events;
CREATE POLICY webhook_events_delete ON webhook_events FOR DELETE USING (
    (SELECT public.current_app_is_superuser())
    OR (company_id = (SELECT public.current_app_company_id()) AND (SELECT public.current_app_is_company_admin()))
);
