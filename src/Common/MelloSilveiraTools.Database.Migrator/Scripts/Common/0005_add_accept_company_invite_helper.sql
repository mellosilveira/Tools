-- ============================================================================
-- Migration: 0005_add_accept_company_invite_helper.sql
-- Context: Common
-- Description: Adds SECURITY DEFINER helper public.accept_company_invite so
--              non-admin users can atomically validate and consume a
--              company_invite action token and activate/upsert their
--              company_memberships row under FORCE ROW LEVEL SECURITY.
-- Database Target: PostgreSQL ONLY (Current application design supports PostgreSQL exclusively).
-- ============================================================================

CREATE OR REPLACE FUNCTION public.accept_company_invite(
    p_token_hash TEXT,
    p_user_id BIGINT
)
RETURNS BIGINT
LANGUAGE plpgsql
SECURITY DEFINER
SET search_path = public
AS $$
DECLARE
    v_session_user_id BIGINT;
    v_token RECORD;
    v_company_active BOOLEAN;
    v_user_active BOOLEAN;
    v_user_status TEXT;
    v_metadata JSONB := '{}'::JSONB;
    v_role TEXT := 'advogado';
    v_access_level TEXT := 'user';
    v_permissions_json TEXT := NULL;
BEGIN
    IF p_token_hash IS NULL OR BTRIM(p_token_hash) = '' THEN
        RAISE EXCEPTION 'Invite token hash is required.' USING ERRCODE = '22023';
    END IF;

    IF p_user_id IS NULL THEN
        RAISE EXCEPTION 'User ID is required to accept a company invite.' USING ERRCODE = '22023';
    END IF;

    v_session_user_id := public.current_app_user_id();
    IF v_session_user_id IS NOT NULL
       AND v_session_user_id <> p_user_id
       AND NOT public.current_app_is_superuser() THEN
        RAISE EXCEPTION 'Cannot accept a company invite on behalf of another user.' USING ERRCODE = '42501';
    END IF;

    SELECT t.id, t.user_id, t.company_id, t.purpose, t.metadata_json, t.expires_at, t.consumed_at
    INTO v_token
    FROM public.user_action_tokens t
    WHERE t.token_hash = p_token_hash
    FOR UPDATE;

    IF NOT FOUND THEN
        RAISE EXCEPTION 'Company invite token not found.' USING ERRCODE = 'P0002';
    END IF;

    IF v_token.purpose <> 'company_invite' THEN
        RAISE EXCEPTION 'Action token is not a company invite.' USING ERRCODE = '22023';
    END IF;

    IF v_token.consumed_at IS NOT NULL THEN
        RAISE EXCEPTION 'Company invite token has already been consumed.' USING ERRCODE = '22023';
    END IF;

    IF v_token.expires_at <= NOW() THEN
        RAISE EXCEPTION 'Company invite token has expired.' USING ERRCODE = '22023';
    END IF;

    IF v_token.company_id IS NULL THEN
        RAISE EXCEPTION 'Company invite token is missing target company_id.' USING ERRCODE = '22023';
    END IF;

    IF v_token.user_id <> p_user_id THEN
        RAISE EXCEPTION 'Company invite token does not belong to the specified user.' USING ERRCODE = '42501';
    END IF;

    SELECT c.is_active
    INTO v_company_active
    FROM public.companies c
    WHERE c.id = v_token.company_id;

    IF NOT FOUND OR v_company_active IS DISTINCT FROM TRUE THEN
        RAISE EXCEPTION 'Target company does not exist or is inactive.' USING ERRCODE = 'P0002';
    END IF;

    SELECT u.is_active, u.status
    INTO v_user_active, v_user_status
    FROM public.users u
    WHERE u.id = p_user_id;

    IF NOT FOUND OR v_user_active IS DISTINCT FROM TRUE OR v_user_status = 'suspended' THEN
        RAISE EXCEPTION 'Target user does not exist, is inactive, or is suspended.' USING ERRCODE = '42501';
    END IF;

    IF v_token.metadata_json IS NOT NULL AND BTRIM(v_token.metadata_json) <> '' THEN
        BEGIN
            v_metadata := v_token.metadata_json::JSONB;
        EXCEPTION WHEN invalid_text_representation THEN
            v_metadata := '{}'::JSONB;
        END;

        v_role := COALESCE(NULLIF(BTRIM(v_metadata ->> 'role'), ''), v_role);
        v_access_level := COALESCE(NULLIF(BTRIM(v_metadata ->> 'access_level'), ''), v_access_level);

        IF v_metadata ? 'permissions_json' AND jsonb_typeof(v_metadata -> 'permissions_json') <> 'null' THEN
            v_permissions_json := CASE
                WHEN jsonb_typeof(v_metadata -> 'permissions_json') = 'string'
                    THEN NULLIF(v_metadata ->> 'permissions_json', '')
                ELSE (v_metadata -> 'permissions_json')::TEXT
            END;
        ELSIF v_metadata ? 'permissions' AND jsonb_typeof(v_metadata -> 'permissions') <> 'null' THEN
            v_permissions_json := (v_metadata -> 'permissions')::TEXT;
        END IF;
    END IF;

    IF v_role NOT IN ('admin', 'socio', 'advogado', 'estagiario', 'financeiro', 'secretaria', 'cliente', 'admin_estudos', 'estudante') THEN
        RAISE EXCEPTION 'Invalid company role in invite metadata: %', v_role USING ERRCODE = '22023';
    END IF;

    UPDATE public.user_action_tokens
    SET consumed_at = NOW()
    WHERE id = v_token.id
      AND consumed_at IS NULL;

    INSERT INTO public.company_memberships (
        company_id, user_id, role, access_level, permissions_json, status, is_active
    )
    VALUES (
        v_token.company_id, p_user_id, v_role, v_access_level, v_permissions_json, 'active', TRUE
    )
    ON CONFLICT (company_id, user_id) DO UPDATE
    SET role = EXCLUDED.role,
        access_level = EXCLUDED.access_level,
        permissions_json = COALESCE(EXCLUDED.permissions_json, public.company_memberships.permissions_json),
        status = 'active',
        is_active = TRUE;

    INSERT INTO public.audit_logs (
        company_id, user_id, action, entity_name, entity_id, details_json
    )
    VALUES (
        v_token.company_id,
        p_user_id,
        'accept_invite',
        'company_memberships',
        p_user_id::TEXT,
        json_build_object('token_id', v_token.id, 'role', v_role, 'access_level', v_access_level)::TEXT
    );

    RETURN v_token.company_id;
END;
$$;

REVOKE ALL ON FUNCTION public.accept_company_invite(TEXT, BIGINT) FROM PUBLIC;
GRANT EXECUTE ON FUNCTION public.accept_company_invite(TEXT, BIGINT) TO tools_app;
