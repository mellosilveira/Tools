-- ============================================================================
-- Migration: 0004_add_external_auth_and_tenancy.sql
-- Context: Common
-- Description: Evolves users for external OAuth/OIDC authentication and account
--              lifecycle states, introduces multi-tenant companies, N:M
--              company_memberships, user_external_logins, user_action_tokens,
--              user_mfa_settings, and audit_logs, adds SECURITY DEFINER
--              tenant/RBAC helper functions, and enforces Row-Level Security.
-- Database Target: PostgreSQL ONLY (Current application design supports PostgreSQL exclusively).
-- ============================================================================

-- 1. Evolve users table for external auth and account lifecycle
ALTER TABLE users
    ALTER COLUMN password_hash DROP NOT NULL,
    ADD COLUMN IF NOT EXISTS email TEXT NULL,
    ADD COLUMN IF NOT EXISTS email_verified BOOLEAN NOT NULL DEFAULT FALSE,
    ADD COLUMN IF NOT EXISTS status TEXT NOT NULL DEFAULT 'active',
    ADD COLUMN IF NOT EXISTS full_name TEXT NULL,
    ADD COLUMN IF NOT EXISTS avatar_url TEXT NULL;

DO $$
BEGIN
    IF NOT EXISTS (
        SELECT 1
        FROM pg_constraint
        WHERE conname = 'ck_users_status'
          AND conrelid = 'public.users'::regclass
    ) THEN
        ALTER TABLE users
            ADD CONSTRAINT ck_users_status
            CHECK (status IN ('pending_verification', 'pending_approval', 'active', 'suspended'));
    END IF;
END
$$;

CREATE UNIQUE INDEX IF NOT EXISTS ux_users_email_lower
    ON users (LOWER(email))
    WHERE email IS NOT NULL;

-- 2. Tenants (companies)
CREATE TABLE IF NOT EXISTS companies (
    id BIGSERIAL PRIMARY KEY,
    creation_timestamp TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    name TEXT NOT NULL,
    trade_name TEXT NULL,
    type TEXT NOT NULL DEFAULT 'escritorio_advocacia',
    industry TEXT NULL,
    description TEXT NULL,
    document TEXT NULL,
    email TEXT NULL,
    phone TEXT NULL,
    address TEXT NULL,
    logo_url TEXT NULL,
    plan TEXT NOT NULL DEFAULT 'standard',
    is_active BOOLEAN NOT NULL DEFAULT TRUE,
    require_mfa BOOLEAN NOT NULL DEFAULT FALSE,
    CONSTRAINT ck_companies_type CHECK (
        type IN ('escritorio_advocacia', 'setor_juridico', 'consultoria_juridica', 'outro')
    )
);

-- 3. N:M company memberships
CREATE TABLE IF NOT EXISTS company_memberships (
    id BIGSERIAL PRIMARY KEY,
    creation_timestamp TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    company_id BIGINT NOT NULL REFERENCES companies (id) ON DELETE CASCADE,
    user_id BIGINT NOT NULL REFERENCES users (id) ON DELETE CASCADE,
    role TEXT NOT NULL,
    access_level TEXT NOT NULL,
    permissions_json TEXT NULL,
    status TEXT NOT NULL DEFAULT 'pending_approval',
    is_active BOOLEAN NOT NULL DEFAULT TRUE,
    CONSTRAINT uq_company_memberships_company_user UNIQUE (company_id, user_id),
    CONSTRAINT ck_company_memberships_role CHECK (
        role IN ('admin', 'socio', 'advogado', 'estagiario', 'financeiro', 'secretaria', 'cliente', 'admin_estudos', 'estudante')
    ),
    CONSTRAINT ck_company_memberships_status CHECK (
        status IN ('pending_approval', 'active', 'suspended')
    )
);

CREATE INDEX IF NOT EXISTS ix_company_memberships_user_active_status
    ON company_memberships (user_id, is_active, status);

CREATE INDEX IF NOT EXISTS ix_company_memberships_company_status
    ON company_memberships (company_id, status);

-- 4. External OAuth/OIDC logins
CREATE TABLE IF NOT EXISTS user_external_logins (
    id BIGSERIAL PRIMARY KEY,
    creation_timestamp TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    user_id BIGINT NOT NULL REFERENCES users (id) ON DELETE CASCADE,
    provider TEXT NOT NULL,
    provider_subject_id TEXT NOT NULL,
    provider_email TEXT NULL,
    CONSTRAINT uq_user_external_logins_provider_subject UNIQUE (provider, provider_subject_id),
    CONSTRAINT ck_user_external_logins_provider CHECK (
        provider IN ('google', 'outlook', 'apple', 'linkedin', 'orcid')
    )
);

CREATE INDEX IF NOT EXISTS ix_user_external_logins_user_id
    ON user_external_logins (user_id);

-- 5. Unified single-use action tokens (SHA-256 hash stored, never plaintext)
-- Note: Row-Level Security (RLS) is intentionally omitted on user_action_tokens
-- because single-use tokens (password_reset, email_verification, company_invite,
-- external_link_confirmation) must be looked up and consumed atomically by
-- SHA-256 token_hash prior to authentication (no app.current_user_id session
-- exists yet). Plaintext tokens are never stored, and no list endpoint may be
-- exposed for this table.
CREATE TABLE IF NOT EXISTS user_action_tokens (
    id BIGSERIAL PRIMARY KEY,
    creation_timestamp TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    user_id BIGINT NOT NULL REFERENCES users (id) ON DELETE CASCADE,
    company_id BIGINT NULL REFERENCES companies (id) ON DELETE CASCADE,
    token_hash TEXT NOT NULL,
    purpose TEXT NOT NULL,
    metadata_json TEXT NULL,
    expires_at TIMESTAMPTZ NOT NULL,
    consumed_at TIMESTAMPTZ NULL,
    CONSTRAINT ck_user_action_tokens_purpose CHECK (
        purpose IN ('password_reset', 'email_verification', 'company_invite', 'external_link_confirmation')
    )
);

CREATE UNIQUE INDEX IF NOT EXISTS ux_user_action_tokens_token_hash
    ON user_action_tokens (token_hash);

CREATE INDEX IF NOT EXISTS ix_user_action_tokens_user_purpose_expires
    ON user_action_tokens (user_id, purpose, expires_at);

-- 6. User MFA (TOTP RFC 6238 + encrypted recovery codes)
CREATE TABLE IF NOT EXISTS user_mfa_settings (
    id BIGSERIAL PRIMARY KEY,
    creation_timestamp TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    user_id BIGINT NOT NULL UNIQUE REFERENCES users (id) ON DELETE CASCADE,
    is_enabled BOOLEAN NOT NULL DEFAULT FALSE,
    totp_secret_encrypted TEXT NOT NULL,
    recovery_codes_encrypted TEXT NOT NULL,
    verified_at TIMESTAMPTZ NULL,
    updated_at TIMESTAMPTZ NOT NULL DEFAULT NOW()
);

-- 7. Domain audit logs
CREATE TABLE IF NOT EXISTS audit_logs (
    id BIGSERIAL PRIMARY KEY,
    creation_timestamp TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    company_id BIGINT NULL REFERENCES companies (id) ON DELETE SET NULL,
    user_id BIGINT NULL REFERENCES users (id) ON DELETE SET NULL,
    action TEXT NOT NULL,
    entity_name TEXT NOT NULL,
    entity_id TEXT NULL,
    details_json TEXT NULL,
    ip_address TEXT NULL
);

CREATE INDEX IF NOT EXISTS ix_audit_logs_company_created
    ON audit_logs (company_id, creation_timestamp DESC);

CREATE INDEX IF NOT EXISTS ix_audit_logs_entity
    ON audit_logs (entity_name, entity_id);

-- 8. Grants to tools_app
GRANT SELECT, INSERT, UPDATE, DELETE ON TABLE companies TO tools_app;
GRANT USAGE, SELECT ON SEQUENCE companies_id_seq TO tools_app;

GRANT SELECT, INSERT, UPDATE, DELETE ON TABLE company_memberships TO tools_app;
GRANT USAGE, SELECT ON SEQUENCE company_memberships_id_seq TO tools_app;

GRANT SELECT, INSERT, UPDATE, DELETE ON TABLE user_external_logins TO tools_app;
GRANT USAGE, SELECT ON SEQUENCE user_external_logins_id_seq TO tools_app;

GRANT SELECT, INSERT, UPDATE, DELETE ON TABLE user_action_tokens TO tools_app;
GRANT USAGE, SELECT ON SEQUENCE user_action_tokens_id_seq TO tools_app;

GRANT SELECT, INSERT, UPDATE, DELETE ON TABLE user_mfa_settings TO tools_app;
GRANT USAGE, SELECT ON SEQUENCE user_mfa_settings_id_seq TO tools_app;

GRANT SELECT, INSERT, UPDATE, DELETE ON TABLE audit_logs TO tools_app;
GRANT USAGE, SELECT ON SEQUENCE audit_logs_id_seq TO tools_app;

-- 9. SECURITY DEFINER RLS context & RBAC helpers
CREATE OR REPLACE FUNCTION public.current_app_user_id()
RETURNS BIGINT
LANGUAGE sql
STABLE
SECURITY DEFINER
SET search_path = public
AS $$
    SELECT u.id
    FROM public.users u
    WHERE u.id = NULLIF(current_setting('app.current_user_id', true), '')::BIGINT
      AND u.is_active = TRUE
      AND u.status = 'active';
$$;

CREATE OR REPLACE FUNCTION public.current_app_is_superuser()
RETURNS BOOLEAN
LANGUAGE sql
STABLE
SECURITY DEFINER
SET search_path = public
AS $$
    SELECT EXISTS (
        SELECT 1
        FROM public.users u
        WHERE u.id = NULLIF(current_setting('app.current_user_id', true), '')::BIGINT
          AND u.is_active = TRUE
          AND u.status = 'active'
          AND u.is_superuser = TRUE
    );
$$;

CREATE OR REPLACE FUNCTION public.current_app_company_id()
RETURNS BIGINT
LANGUAGE sql
STABLE
SECURITY DEFINER
SET search_path = public
AS $$
    SELECT c.id
    FROM public.companies c
    WHERE c.id = NULLIF(current_setting('app.current_company_id', true), '')::BIGINT
      AND (
          public.current_app_is_superuser()
          OR (
              c.is_active = TRUE
              AND EXISTS (
                  SELECT 1
                  FROM public.company_memberships m
                  WHERE m.company_id = c.id
                    AND m.user_id = public.current_app_user_id()
                    AND m.is_active = TRUE
                    AND m.status = 'active'
              )
          )
      );
$$;

CREATE OR REPLACE FUNCTION public.current_app_company_role()
RETURNS TEXT
LANGUAGE sql
STABLE
SECURITY DEFINER
SET search_path = public
AS $$
    SELECT m.role
    FROM public.company_memberships m
    INNER JOIN public.companies c ON c.id = m.company_id
    WHERE m.company_id = public.current_app_company_id()
      AND m.user_id = public.current_app_user_id()
      AND m.is_active = TRUE
      AND m.status = 'active'
      AND c.is_active = TRUE;
$$;

CREATE OR REPLACE FUNCTION public.current_app_is_client_portal()
RETURNS BOOLEAN
LANGUAGE sql
STABLE
SECURITY DEFINER
SET search_path = public
AS $$
    SELECT COALESCE(public.current_app_company_role() = 'cliente', FALSE);
$$;

CREATE OR REPLACE FUNCTION public.current_app_is_company_admin()
RETURNS BOOLEAN
LANGUAGE sql
STABLE
SECURITY DEFINER
SET search_path = public
AS $$
    SELECT (
        public.current_app_is_superuser()
        OR COALESCE(public.current_app_company_role() IN ('admin', 'socio'), FALSE)
    );
$$;

REVOKE ALL ON FUNCTION public.current_app_user_id() FROM PUBLIC;
GRANT EXECUTE ON FUNCTION public.current_app_user_id() TO tools_app;

REVOKE ALL ON FUNCTION public.current_app_is_superuser() FROM PUBLIC;
GRANT EXECUTE ON FUNCTION public.current_app_is_superuser() TO tools_app;

REVOKE ALL ON FUNCTION public.current_app_company_id() FROM PUBLIC;
GRANT EXECUTE ON FUNCTION public.current_app_company_id() TO tools_app;

REVOKE ALL ON FUNCTION public.current_app_company_role() FROM PUBLIC;
GRANT EXECUTE ON FUNCTION public.current_app_company_role() TO tools_app;

REVOKE ALL ON FUNCTION public.current_app_is_client_portal() FROM PUBLIC;
GRANT EXECUTE ON FUNCTION public.current_app_is_client_portal() TO tools_app;

CREATE OR REPLACE FUNCTION public.find_user_id_by_external_login(p_provider TEXT, p_subject_id TEXT)
RETURNS BIGINT
LANGUAGE sql
STABLE
SECURITY DEFINER
SET search_path = public
AS $$
    SELECT l.user_id
    FROM public.user_external_logins l
    WHERE l.provider = p_provider
      AND l.provider_subject_id = p_subject_id
    LIMIT 1;
$$;

CREATE OR REPLACE FUNCTION public.is_user_mfa_enabled(p_user_id BIGINT)
RETURNS BOOLEAN
LANGUAGE sql
STABLE
SECURITY DEFINER
SET search_path = public
AS $$
    SELECT COALESCE((
        SELECT m.is_enabled
        FROM public.user_mfa_settings m
        WHERE m.user_id = p_user_id
        LIMIT 1
    ), FALSE);
$$;

CREATE OR REPLACE FUNCTION public.create_company_with_admin(
    p_name TEXT,
    p_trade_name TEXT,
    p_type TEXT,
    p_industry TEXT,
    p_description TEXT,
    p_document TEXT,
    p_email TEXT,
    p_phone TEXT,
    p_address TEXT,
    p_logo_url TEXT,
    p_plan TEXT,
    p_require_mfa BOOLEAN,
    p_ip_address TEXT
)
RETURNS BIGINT
LANGUAGE plpgsql
SECURITY DEFINER
SET search_path = public
AS $$
DECLARE
    v_user_id BIGINT;
    v_company_id BIGINT;
BEGIN
    v_user_id := public.current_app_user_id();
    IF v_user_id IS NULL THEN
        RAISE EXCEPTION 'Authenticated active user is required to create a company.' USING ERRCODE = '42501';
    END IF;

    INSERT INTO public.companies (
        name, trade_name, type, industry, description, document,
        email, phone, address, logo_url, plan, is_active, require_mfa
    )
    VALUES (
        p_name, p_trade_name, COALESCE(NULLIF(p_type, ''), 'escritorio_advocacia'), p_industry,
        p_description, p_document, p_email, p_phone, p_address, p_logo_url,
        COALESCE(NULLIF(p_plan, ''), 'standard'), TRUE, COALESCE(p_require_mfa, FALSE)
    )
    RETURNING id INTO v_company_id;

    INSERT INTO public.company_memberships (
        company_id, user_id, role, access_level, status, is_active
    )
    VALUES (
        v_company_id, v_user_id, 'admin', 'admin', 'active', TRUE
    );

    INSERT INTO public.audit_logs (
        company_id, user_id, action, entity_name, entity_id, details_json, ip_address
    )
    VALUES (
        v_company_id, v_user_id, 'create', 'companies', v_company_id::TEXT,
        json_build_object('name', p_name, 'type', p_type)::TEXT, p_ip_address
    );

    RETURN v_company_id;
END;
$$;

REVOKE ALL ON FUNCTION public.current_app_is_company_admin() FROM PUBLIC;
GRANT EXECUTE ON FUNCTION public.current_app_is_company_admin() TO tools_app;

REVOKE ALL ON FUNCTION public.find_user_id_by_external_login(TEXT, TEXT) FROM PUBLIC;
GRANT EXECUTE ON FUNCTION public.find_user_id_by_external_login(TEXT, TEXT) TO tools_app;

REVOKE ALL ON FUNCTION public.is_user_mfa_enabled(BIGINT) FROM PUBLIC;
GRANT EXECUTE ON FUNCTION public.is_user_mfa_enabled(BIGINT) TO tools_app;

REVOKE ALL ON FUNCTION public.create_company_with_admin(TEXT, TEXT, TEXT, TEXT, TEXT, TEXT, TEXT, TEXT, TEXT, TEXT, TEXT, BOOLEAN, TEXT) FROM PUBLIC;
GRANT EXECUTE ON FUNCTION public.create_company_with_admin(TEXT, TEXT, TEXT, TEXT, TEXT, TEXT, TEXT, TEXT, TEXT, TEXT, TEXT, BOOLEAN, TEXT) TO tools_app;

-- 10. Row-Level Security policies

-- companies
ALTER TABLE companies ENABLE ROW LEVEL SECURITY;
ALTER TABLE companies FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS companies_select ON companies;
CREATE POLICY companies_select ON companies
    FOR SELECT
    USING (
        (SELECT public.current_app_is_superuser())
        OR id = (SELECT public.current_app_company_id())
        OR EXISTS (
            SELECT 1
            FROM public.company_memberships m
            WHERE m.company_id = companies.id
              AND m.user_id = (SELECT public.current_app_user_id())
              AND m.is_active = TRUE
        )
    );

DROP POLICY IF EXISTS companies_insert ON companies;
CREATE POLICY companies_insert ON companies
    FOR INSERT
    WITH CHECK (
        (SELECT public.current_app_is_superuser())
    );

DROP POLICY IF EXISTS companies_update ON companies;
CREATE POLICY companies_update ON companies
    FOR UPDATE
    USING (
        (SELECT public.current_app_is_superuser())
        OR (
            id = (SELECT public.current_app_company_id())
            AND (SELECT public.current_app_is_company_admin())
        )
    )
    WITH CHECK (
        (SELECT public.current_app_is_superuser())
        OR (
            id = (SELECT public.current_app_company_id())
            AND (SELECT public.current_app_is_company_admin())
        )
    );

DROP POLICY IF EXISTS companies_delete ON companies;
CREATE POLICY companies_delete ON companies
    FOR DELETE
    USING (
        (SELECT public.current_app_is_superuser())
    );

-- company_memberships
ALTER TABLE company_memberships ENABLE ROW LEVEL SECURITY;
ALTER TABLE company_memberships FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS company_memberships_select ON company_memberships;
CREATE POLICY company_memberships_select ON company_memberships
    FOR SELECT
    USING (
        (SELECT public.current_app_is_superuser())
        OR user_id = (SELECT public.current_app_user_id())
        OR (
            company_id = (SELECT public.current_app_company_id())
            AND NOT (SELECT public.current_app_is_client_portal())
        )
    );

DROP POLICY IF EXISTS company_memberships_insert ON company_memberships;
CREATE POLICY company_memberships_insert ON company_memberships
    FOR INSERT
    WITH CHECK (
        (SELECT public.current_app_is_superuser())
        OR (
            company_id = (SELECT public.current_app_company_id())
            AND (SELECT public.current_app_is_company_admin())
        )
    );

DROP POLICY IF EXISTS company_memberships_update ON company_memberships;
CREATE POLICY company_memberships_update ON company_memberships
    FOR UPDATE
    USING (
        (SELECT public.current_app_is_superuser())
        OR (
            company_id = (SELECT public.current_app_company_id())
            AND (SELECT public.current_app_is_company_admin())
        )
    )
    WITH CHECK (
        (SELECT public.current_app_is_superuser())
        OR (
            company_id = (SELECT public.current_app_company_id())
            AND (SELECT public.current_app_is_company_admin())
        )
    );

DROP POLICY IF EXISTS company_memberships_delete ON company_memberships;
CREATE POLICY company_memberships_delete ON company_memberships
    FOR DELETE
    USING (
        (SELECT public.current_app_is_superuser())
        OR (
            company_id = (SELECT public.current_app_company_id())
            AND (SELECT public.current_app_is_company_admin())
        )
    );

-- audit_logs
ALTER TABLE audit_logs ENABLE ROW LEVEL SECURITY;
ALTER TABLE audit_logs FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS audit_logs_select ON audit_logs;
CREATE POLICY audit_logs_select ON audit_logs
    FOR SELECT
    USING (
        (SELECT public.current_app_is_superuser())
        OR (
            company_id = (SELECT public.current_app_company_id())
            AND (SELECT public.current_app_is_company_admin())
        )
    );

DROP POLICY IF EXISTS audit_logs_insert ON audit_logs;
CREATE POLICY audit_logs_insert ON audit_logs
    FOR INSERT
    WITH CHECK (
        (SELECT public.current_app_is_superuser())
        OR (
            company_id = (SELECT public.current_app_company_id())
            AND user_id = (SELECT public.current_app_user_id())
        )
        OR (
            company_id IS NULL
            AND user_id IS NOT DISTINCT FROM (SELECT public.current_app_user_id())
        )
    );

DROP POLICY IF EXISTS audit_logs_update ON audit_logs;
CREATE POLICY audit_logs_update ON audit_logs
    FOR UPDATE
    USING (
        (SELECT public.current_app_is_superuser())
    )
    WITH CHECK (
        (SELECT public.current_app_is_superuser())
    );

DROP POLICY IF EXISTS audit_logs_delete ON audit_logs;
CREATE POLICY audit_logs_delete ON audit_logs
    FOR DELETE
    USING (
        (SELECT public.current_app_is_superuser())
    );

-- user_external_logins
ALTER TABLE user_external_logins ENABLE ROW LEVEL SECURITY;
ALTER TABLE user_external_logins FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS user_external_logins_select ON user_external_logins;
CREATE POLICY user_external_logins_select ON user_external_logins
    FOR SELECT
    USING (
        user_id = (SELECT public.current_app_user_id())
        OR (SELECT public.current_app_is_superuser())
    );

DROP POLICY IF EXISTS user_external_logins_insert ON user_external_logins;
CREATE POLICY user_external_logins_insert ON user_external_logins
    FOR INSERT
    WITH CHECK (
        user_id = (SELECT public.current_app_user_id())
        OR (SELECT public.current_app_is_superuser())
    );

DROP POLICY IF EXISTS user_external_logins_update ON user_external_logins;
CREATE POLICY user_external_logins_update ON user_external_logins
    FOR UPDATE
    USING (
        user_id = (SELECT public.current_app_user_id())
        OR (SELECT public.current_app_is_superuser())
    )
    WITH CHECK (
        user_id = (SELECT public.current_app_user_id())
        OR (SELECT public.current_app_is_superuser())
    );

DROP POLICY IF EXISTS user_external_logins_delete ON user_external_logins;
CREATE POLICY user_external_logins_delete ON user_external_logins
    FOR DELETE
    USING (
        user_id = (SELECT public.current_app_user_id())
        OR (SELECT public.current_app_is_superuser())
    );

-- user_mfa_settings
ALTER TABLE user_mfa_settings ENABLE ROW LEVEL SECURITY;
ALTER TABLE user_mfa_settings FORCE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS user_mfa_settings_select ON user_mfa_settings;
CREATE POLICY user_mfa_settings_select ON user_mfa_settings
    FOR SELECT
    USING (
        user_id = (SELECT public.current_app_user_id())
        OR (SELECT public.current_app_is_superuser())
    );

DROP POLICY IF EXISTS user_mfa_settings_insert ON user_mfa_settings;
CREATE POLICY user_mfa_settings_insert ON user_mfa_settings
    FOR INSERT
    WITH CHECK (
        user_id = (SELECT public.current_app_user_id())
        OR (SELECT public.current_app_is_superuser())
    );

DROP POLICY IF EXISTS user_mfa_settings_update ON user_mfa_settings;
CREATE POLICY user_mfa_settings_update ON user_mfa_settings
    FOR UPDATE
    USING (
        user_id = (SELECT public.current_app_user_id())
        OR (SELECT public.current_app_is_superuser())
    )
    WITH CHECK (
        user_id = (SELECT public.current_app_user_id())
        OR (SELECT public.current_app_is_superuser())
    );

DROP POLICY IF EXISTS user_mfa_settings_delete ON user_mfa_settings;
CREATE POLICY user_mfa_settings_delete ON user_mfa_settings
    FOR DELETE
    USING (
        user_id = (SELECT public.current_app_user_id())
        OR (SELECT public.current_app_is_superuser())
    );
