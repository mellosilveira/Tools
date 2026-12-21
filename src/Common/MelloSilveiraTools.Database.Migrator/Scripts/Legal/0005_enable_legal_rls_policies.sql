-- ============================================================================
-- Migration: 0005_enable_legal_rls_policies.sql
-- Context: Legal
-- Description: Grants table/sequence privileges to tools_app, defines
--              SECURITY DEFINER ClientPortal ownership helpers (preventing
--              RLS recursion), and enables + forces multi-tenant Row-Level
--              Security across all 27 Legal tables with strict ClientPortal
--              ('cliente' role) isolation.
-- Database Target: PostgreSQL ONLY (Current application design supports PostgreSQL exclusively).
-- ============================================================================

-- 1. SECURITY DEFINER ClientPortal helpers (avoid recursive RLS subqueries)
CREATE OR REPLACE FUNCTION public.current_app_is_portal_client(p_client_id BIGINT)
RETURNS BOOLEAN
LANGUAGE sql
STABLE
SECURITY DEFINER
SET search_path = public
AS $$
    SELECT (
        p_client_id IS NOT NULL
        AND public.current_app_is_client_portal()
        AND EXISTS (
            SELECT 1
            FROM public.clients c
            WHERE c.id = p_client_id
              AND c.company_id = public.current_app_company_id()
              AND c.portal_user_id = public.current_app_user_id()
              AND c.is_deleted = FALSE
        )
    );
$$;

CREATE OR REPLACE FUNCTION public.current_app_is_portal_case(p_case_id BIGINT)
RETURNS BOOLEAN
LANGUAGE sql
STABLE
SECURITY DEFINER
SET search_path = public
AS $$
    SELECT (
        p_case_id IS NOT NULL
        AND public.current_app_is_client_portal()
        AND EXISTS (
            SELECT 1
            FROM public.legal_cases lc
            INNER JOIN public.clients c ON c.id = lc.client_id
            WHERE lc.id = p_case_id
              AND lc.company_id = public.current_app_company_id()
              AND lc.visible_in_portal = TRUE
              AND lc.is_deleted = FALSE
              AND c.company_id = public.current_app_company_id()
              AND c.portal_user_id = public.current_app_user_id()
              AND c.is_deleted = FALSE
        )
    );
$$;

REVOKE ALL ON FUNCTION public.current_app_is_portal_client(BIGINT) FROM PUBLIC;
GRANT EXECUTE ON FUNCTION public.current_app_is_portal_client(BIGINT) TO tools_app;

REVOKE ALL ON FUNCTION public.current_app_is_portal_case(BIGINT) FROM PUBLIC;
GRANT EXECUTE ON FUNCTION public.current_app_is_portal_case(BIGINT) TO tools_app;

-- 2. Grants to tools_app (all 27 tables + sequences)
GRANT SELECT, INSERT, UPDATE, DELETE ON TABLE
    clients, legal_cases, legal_leads, case_movements, case_tasks, case_comments,
    legal_deadlines, court_holidays, monitored_oabs, official_publications,
    document_templates, documents, contract_documents, document_comments, document_requests,
    fee_agreements, financial_transactions, time_entries, user_access_levels, ai_provider_configs, integration_settings,
    exam_contests, questions, question_options, question_answers, study_trails, user_progress
TO tools_app;

GRANT USAGE, SELECT ON SEQUENCE
    clients_id_seq, legal_cases_id_seq, legal_leads_id_seq, case_movements_id_seq, case_tasks_id_seq, case_comments_id_seq,
    legal_deadlines_id_seq, court_holidays_id_seq, monitored_oabs_id_seq, official_publications_id_seq,
    document_templates_id_seq, documents_id_seq, contract_documents_id_seq, document_comments_id_seq, document_requests_id_seq,
    fee_agreements_id_seq, financial_transactions_id_seq, time_entries_id_seq, user_access_levels_id_seq, ai_provider_configs_id_seq, integration_settings_id_seq,
    exam_contests_id_seq, questions_id_seq, question_options_id_seq, question_answers_id_seq, study_trails_id_seq, user_progress_id_seq
TO tools_app;

-- 3. Enable + FORCE ROW LEVEL SECURITY on all 27 Legal tables
ALTER TABLE clients ENABLE ROW LEVEL SECURITY;
ALTER TABLE clients FORCE ROW LEVEL SECURITY;
ALTER TABLE legal_cases ENABLE ROW LEVEL SECURITY;
ALTER TABLE legal_cases FORCE ROW LEVEL SECURITY;
ALTER TABLE legal_leads ENABLE ROW LEVEL SECURITY;
ALTER TABLE legal_leads FORCE ROW LEVEL SECURITY;
ALTER TABLE case_movements ENABLE ROW LEVEL SECURITY;
ALTER TABLE case_movements FORCE ROW LEVEL SECURITY;
ALTER TABLE case_tasks ENABLE ROW LEVEL SECURITY;
ALTER TABLE case_tasks FORCE ROW LEVEL SECURITY;
ALTER TABLE case_comments ENABLE ROW LEVEL SECURITY;
ALTER TABLE case_comments FORCE ROW LEVEL SECURITY;
ALTER TABLE legal_deadlines ENABLE ROW LEVEL SECURITY;
ALTER TABLE legal_deadlines FORCE ROW LEVEL SECURITY;
ALTER TABLE court_holidays ENABLE ROW LEVEL SECURITY;
ALTER TABLE court_holidays FORCE ROW LEVEL SECURITY;
ALTER TABLE monitored_oabs ENABLE ROW LEVEL SECURITY;
ALTER TABLE monitored_oabs FORCE ROW LEVEL SECURITY;
ALTER TABLE official_publications ENABLE ROW LEVEL SECURITY;
ALTER TABLE official_publications FORCE ROW LEVEL SECURITY;
ALTER TABLE document_templates ENABLE ROW LEVEL SECURITY;
ALTER TABLE document_templates FORCE ROW LEVEL SECURITY;
ALTER TABLE documents ENABLE ROW LEVEL SECURITY;
ALTER TABLE documents FORCE ROW LEVEL SECURITY;
ALTER TABLE contract_documents ENABLE ROW LEVEL SECURITY;
ALTER TABLE contract_documents FORCE ROW LEVEL SECURITY;
ALTER TABLE document_comments ENABLE ROW LEVEL SECURITY;
ALTER TABLE document_comments FORCE ROW LEVEL SECURITY;
ALTER TABLE document_requests ENABLE ROW LEVEL SECURITY;
ALTER TABLE document_requests FORCE ROW LEVEL SECURITY;
ALTER TABLE fee_agreements ENABLE ROW LEVEL SECURITY;
ALTER TABLE fee_agreements FORCE ROW LEVEL SECURITY;
ALTER TABLE financial_transactions ENABLE ROW LEVEL SECURITY;
ALTER TABLE financial_transactions FORCE ROW LEVEL SECURITY;
ALTER TABLE time_entries ENABLE ROW LEVEL SECURITY;
ALTER TABLE time_entries FORCE ROW LEVEL SECURITY;
ALTER TABLE user_access_levels ENABLE ROW LEVEL SECURITY;
ALTER TABLE user_access_levels FORCE ROW LEVEL SECURITY;
ALTER TABLE ai_provider_configs ENABLE ROW LEVEL SECURITY;
ALTER TABLE ai_provider_configs FORCE ROW LEVEL SECURITY;
ALTER TABLE integration_settings ENABLE ROW LEVEL SECURITY;
ALTER TABLE integration_settings FORCE ROW LEVEL SECURITY;
ALTER TABLE exam_contests ENABLE ROW LEVEL SECURITY;
ALTER TABLE exam_contests FORCE ROW LEVEL SECURITY;
ALTER TABLE questions ENABLE ROW LEVEL SECURITY;
ALTER TABLE questions FORCE ROW LEVEL SECURITY;
ALTER TABLE question_options ENABLE ROW LEVEL SECURITY;
ALTER TABLE question_options FORCE ROW LEVEL SECURITY;
ALTER TABLE question_answers ENABLE ROW LEVEL SECURITY;
ALTER TABLE question_answers FORCE ROW LEVEL SECURITY;
ALTER TABLE study_trails ENABLE ROW LEVEL SECURITY;
ALTER TABLE study_trails FORCE ROW LEVEL SECURITY;
ALTER TABLE user_progress ENABLE ROW LEVEL SECURITY;
ALTER TABLE user_progress FORCE ROW LEVEL SECURITY;

-- ============================================================================
-- 4. Core / CRM policies
-- ============================================================================

-- clients (ClientPortal: SELECT own record only)
DROP POLICY IF EXISTS clients_select ON clients;
CREATE POLICY clients_select ON clients FOR SELECT USING (
    (SELECT public.current_app_is_superuser())
    OR (
        company_id = (SELECT public.current_app_company_id())
        AND (
            NOT (SELECT public.current_app_is_client_portal())
            OR (portal_user_id = (SELECT public.current_app_user_id()) AND is_deleted = FALSE)
        )
    )
);
DROP POLICY IF EXISTS clients_insert ON clients;
CREATE POLICY clients_insert ON clients FOR INSERT WITH CHECK (
    (SELECT public.current_app_is_superuser())
    OR (company_id = (SELECT public.current_app_company_id()) AND NOT (SELECT public.current_app_is_client_portal()))
);
DROP POLICY IF EXISTS clients_update ON clients;
CREATE POLICY clients_update ON clients FOR UPDATE
    USING ((SELECT public.current_app_is_superuser()) OR (company_id = (SELECT public.current_app_company_id()) AND NOT (SELECT public.current_app_is_client_portal())))
    WITH CHECK ((SELECT public.current_app_is_superuser()) OR (company_id = (SELECT public.current_app_company_id()) AND NOT (SELECT public.current_app_is_client_portal())));
DROP POLICY IF EXISTS clients_delete ON clients;
CREATE POLICY clients_delete ON clients FOR DELETE USING (
    (SELECT public.current_app_is_superuser())
    OR (company_id = (SELECT public.current_app_company_id()) AND (SELECT public.current_app_is_company_admin()))
);

-- legal_cases (ClientPortal: SELECT own portal-visible non-deleted cases only)
DROP POLICY IF EXISTS legal_cases_select ON legal_cases;
CREATE POLICY legal_cases_select ON legal_cases FOR SELECT USING (
    (SELECT public.current_app_is_superuser())
    OR (
        company_id = (SELECT public.current_app_company_id())
        AND (
            NOT (SELECT public.current_app_is_client_portal())
            OR (
                public.current_app_is_portal_client(client_id)
                AND visible_in_portal = TRUE
                AND is_deleted = FALSE
                AND confidentiality_level IN ('público', 'publico', 'interno')
            )
        )
    )
);
DROP POLICY IF EXISTS legal_cases_insert ON legal_cases;
CREATE POLICY legal_cases_insert ON legal_cases FOR INSERT WITH CHECK (
    (SELECT public.current_app_is_superuser())
    OR (company_id = (SELECT public.current_app_company_id()) AND NOT (SELECT public.current_app_is_client_portal()))
);
DROP POLICY IF EXISTS legal_cases_update ON legal_cases;
CREATE POLICY legal_cases_update ON legal_cases FOR UPDATE
    USING ((SELECT public.current_app_is_superuser()) OR (company_id = (SELECT public.current_app_company_id()) AND NOT (SELECT public.current_app_is_client_portal())))
    WITH CHECK ((SELECT public.current_app_is_superuser()) OR (company_id = (SELECT public.current_app_company_id()) AND NOT (SELECT public.current_app_is_client_portal())));
DROP POLICY IF EXISTS legal_cases_delete ON legal_cases;
CREATE POLICY legal_cases_delete ON legal_cases FOR DELETE USING (
    (SELECT public.current_app_is_superuser())
    OR (company_id = (SELECT public.current_app_company_id()) AND (SELECT public.current_app_is_company_admin()))
);

-- legal_leads (blocked for ClientPortal)
DROP POLICY IF EXISTS legal_leads_select ON legal_leads;
CREATE POLICY legal_leads_select ON legal_leads FOR SELECT USING (
    (SELECT public.current_app_is_superuser())
    OR (company_id = (SELECT public.current_app_company_id()) AND NOT (SELECT public.current_app_is_client_portal()))
);
DROP POLICY IF EXISTS legal_leads_insert ON legal_leads;
CREATE POLICY legal_leads_insert ON legal_leads FOR INSERT WITH CHECK (
    (SELECT public.current_app_is_superuser())
    OR (company_id = (SELECT public.current_app_company_id()) AND NOT (SELECT public.current_app_is_client_portal()))
);
DROP POLICY IF EXISTS legal_leads_update ON legal_leads;
CREATE POLICY legal_leads_update ON legal_leads FOR UPDATE
    USING ((SELECT public.current_app_is_superuser()) OR (company_id = (SELECT public.current_app_company_id()) AND NOT (SELECT public.current_app_is_client_portal())))
    WITH CHECK ((SELECT public.current_app_is_superuser()) OR (company_id = (SELECT public.current_app_company_id()) AND NOT (SELECT public.current_app_is_client_portal())));
DROP POLICY IF EXISTS legal_leads_delete ON legal_leads;
CREATE POLICY legal_leads_delete ON legal_leads FOR DELETE USING (
    (SELECT public.current_app_is_superuser())
    OR (company_id = (SELECT public.current_app_company_id()) AND (SELECT public.current_app_is_company_admin()))
);

-- case_movements (ClientPortal: SELECT visible_in_portal = TRUE on own portal-visible case only)
DROP POLICY IF EXISTS case_movements_select ON case_movements;
CREATE POLICY case_movements_select ON case_movements FOR SELECT USING (
    (SELECT public.current_app_is_superuser())
    OR (
        company_id = (SELECT public.current_app_company_id())
        AND (
            NOT (SELECT public.current_app_is_client_portal())
            OR (visible_in_portal = TRUE AND public.current_app_is_portal_case(case_id))
        )
    )
);
DROP POLICY IF EXISTS case_movements_insert ON case_movements;
CREATE POLICY case_movements_insert ON case_movements FOR INSERT WITH CHECK (
    (SELECT public.current_app_is_superuser())
    OR (company_id = (SELECT public.current_app_company_id()) AND NOT (SELECT public.current_app_is_client_portal()))
);
DROP POLICY IF EXISTS case_movements_update ON case_movements;
CREATE POLICY case_movements_update ON case_movements FOR UPDATE
    USING ((SELECT public.current_app_is_superuser()) OR (company_id = (SELECT public.current_app_company_id()) AND NOT (SELECT public.current_app_is_client_portal())))
    WITH CHECK ((SELECT public.current_app_is_superuser()) OR (company_id = (SELECT public.current_app_company_id()) AND NOT (SELECT public.current_app_is_client_portal())));
DROP POLICY IF EXISTS case_movements_delete ON case_movements;
CREATE POLICY case_movements_delete ON case_movements FOR DELETE USING (
    (SELECT public.current_app_is_superuser())
    OR (company_id = (SELECT public.current_app_company_id()) AND (SELECT public.current_app_is_company_admin()))
);

-- case_tasks (blocked for ClientPortal)
DROP POLICY IF EXISTS case_tasks_select ON case_tasks;
CREATE POLICY case_tasks_select ON case_tasks FOR SELECT USING (
    (SELECT public.current_app_is_superuser())
    OR (company_id = (SELECT public.current_app_company_id()) AND NOT (SELECT public.current_app_is_client_portal()))
);
DROP POLICY IF EXISTS case_tasks_insert ON case_tasks;
CREATE POLICY case_tasks_insert ON case_tasks FOR INSERT WITH CHECK (
    (SELECT public.current_app_is_superuser())
    OR (company_id = (SELECT public.current_app_company_id()) AND NOT (SELECT public.current_app_is_client_portal()))
);
DROP POLICY IF EXISTS case_tasks_update ON case_tasks;
CREATE POLICY case_tasks_update ON case_tasks FOR UPDATE
    USING ((SELECT public.current_app_is_superuser()) OR (company_id = (SELECT public.current_app_company_id()) AND NOT (SELECT public.current_app_is_client_portal())))
    WITH CHECK ((SELECT public.current_app_is_superuser()) OR (company_id = (SELECT public.current_app_company_id()) AND NOT (SELECT public.current_app_is_client_portal())));
DROP POLICY IF EXISTS case_tasks_delete ON case_tasks;
CREATE POLICY case_tasks_delete ON case_tasks FOR DELETE USING (
    (SELECT public.current_app_is_superuser())
    OR (company_id = (SELECT public.current_app_company_id()) AND (SELECT public.current_app_is_company_admin()))
);

-- case_comments (blocked for ClientPortal)
DROP POLICY IF EXISTS case_comments_select ON case_comments;
CREATE POLICY case_comments_select ON case_comments FOR SELECT USING (
    (SELECT public.current_app_is_superuser())
    OR (company_id = (SELECT public.current_app_company_id()) AND NOT (SELECT public.current_app_is_client_portal()))
);
DROP POLICY IF EXISTS case_comments_insert ON case_comments;
CREATE POLICY case_comments_insert ON case_comments FOR INSERT WITH CHECK (
    (SELECT public.current_app_is_superuser())
    OR (
        company_id = (SELECT public.current_app_company_id())
        AND NOT (SELECT public.current_app_is_client_portal())
        AND user_id = (SELECT public.current_app_user_id())
    )
);
DROP POLICY IF EXISTS case_comments_update ON case_comments;
CREATE POLICY case_comments_update ON case_comments FOR UPDATE
    USING (
        (SELECT public.current_app_is_superuser())
        OR (company_id = (SELECT public.current_app_company_id()) AND NOT (SELECT public.current_app_is_client_portal()) AND user_id = (SELECT public.current_app_user_id()))
    )
    WITH CHECK (
        (SELECT public.current_app_is_superuser())
        OR (company_id = (SELECT public.current_app_company_id()) AND NOT (SELECT public.current_app_is_client_portal()) AND user_id = (SELECT public.current_app_user_id()))
    );
DROP POLICY IF EXISTS case_comments_delete ON case_comments;
CREATE POLICY case_comments_delete ON case_comments FOR DELETE USING (
    (SELECT public.current_app_is_superuser())
    OR (
        company_id = (SELECT public.current_app_company_id())
        AND NOT (SELECT public.current_app_is_client_portal())
        AND ((SELECT public.current_app_is_company_admin()) OR user_id = (SELECT public.current_app_user_id()))
    )
);

-- legal_deadlines (ClientPortal: SELECT portal-visible hearings/expertises/diligences on own client or portal-visible case)
DROP POLICY IF EXISTS legal_deadlines_select ON legal_deadlines;
CREATE POLICY legal_deadlines_select ON legal_deadlines FOR SELECT USING (
    (SELECT public.current_app_is_superuser())
    OR (
        company_id = (SELECT public.current_app_company_id())
        AND (
            NOT (SELECT public.current_app_is_client_portal())
            OR (
                visible_in_portal = TRUE
                AND deadline_type IN ('audiencia', 'pericia', 'diligencia')
                AND (
                    public.current_app_is_portal_client(client_id)
                    OR public.current_app_is_portal_case(case_id)
                )
            )
        )
    )
);
DROP POLICY IF EXISTS legal_deadlines_insert ON legal_deadlines;
CREATE POLICY legal_deadlines_insert ON legal_deadlines FOR INSERT WITH CHECK (
    (SELECT public.current_app_is_superuser())
    OR (company_id = (SELECT public.current_app_company_id()) AND NOT (SELECT public.current_app_is_client_portal()))
);
DROP POLICY IF EXISTS legal_deadlines_update ON legal_deadlines;
CREATE POLICY legal_deadlines_update ON legal_deadlines FOR UPDATE
    USING ((SELECT public.current_app_is_superuser()) OR (company_id = (SELECT public.current_app_company_id()) AND NOT (SELECT public.current_app_is_client_portal())))
    WITH CHECK ((SELECT public.current_app_is_superuser()) OR (company_id = (SELECT public.current_app_company_id()) AND NOT (SELECT public.current_app_is_client_portal())));
DROP POLICY IF EXISTS legal_deadlines_delete ON legal_deadlines;
CREATE POLICY legal_deadlines_delete ON legal_deadlines FOR DELETE USING (
    (SELECT public.current_app_is_superuser())
    OR (company_id = (SELECT public.current_app_company_id()) AND (SELECT public.current_app_is_company_admin()))
);

-- court_holidays (global company_id IS NULL readable by internal tenant users; writes admin-only; blocked for ClientPortal)
DROP POLICY IF EXISTS court_holidays_select ON court_holidays;
CREATE POLICY court_holidays_select ON court_holidays FOR SELECT USING (
    (SELECT public.current_app_is_superuser())
    OR (
        (company_id IS NULL OR company_id = (SELECT public.current_app_company_id()))
        AND (SELECT public.current_app_company_id()) IS NOT NULL
        AND NOT (SELECT public.current_app_is_client_portal())
    )
);
DROP POLICY IF EXISTS court_holidays_insert ON court_holidays;
CREATE POLICY court_holidays_insert ON court_holidays FOR INSERT WITH CHECK (
    (SELECT public.current_app_is_superuser())
    OR (company_id = (SELECT public.current_app_company_id()) AND (SELECT public.current_app_is_company_admin()))
);
DROP POLICY IF EXISTS court_holidays_update ON court_holidays;
CREATE POLICY court_holidays_update ON court_holidays FOR UPDATE
    USING ((SELECT public.current_app_is_superuser()) OR (company_id = (SELECT public.current_app_company_id()) AND (SELECT public.current_app_is_company_admin())))
    WITH CHECK ((SELECT public.current_app_is_superuser()) OR (company_id = (SELECT public.current_app_company_id()) AND (SELECT public.current_app_is_company_admin())));
DROP POLICY IF EXISTS court_holidays_delete ON court_holidays;
CREATE POLICY court_holidays_delete ON court_holidays FOR DELETE USING (
    (SELECT public.current_app_is_superuser())
    OR (company_id = (SELECT public.current_app_company_id()) AND (SELECT public.current_app_is_company_admin()))
);

-- monitored_oabs (blocked for ClientPortal)
DROP POLICY IF EXISTS monitored_oabs_select ON monitored_oabs;
CREATE POLICY monitored_oabs_select ON monitored_oabs FOR SELECT USING (
    (SELECT public.current_app_is_superuser())
    OR (company_id = (SELECT public.current_app_company_id()) AND NOT (SELECT public.current_app_is_client_portal()))
);
DROP POLICY IF EXISTS monitored_oabs_insert ON monitored_oabs;
CREATE POLICY monitored_oabs_insert ON monitored_oabs FOR INSERT WITH CHECK (
    (SELECT public.current_app_is_superuser())
    OR (company_id = (SELECT public.current_app_company_id()) AND NOT (SELECT public.current_app_is_client_portal()))
);
DROP POLICY IF EXISTS monitored_oabs_update ON monitored_oabs;
CREATE POLICY monitored_oabs_update ON monitored_oabs FOR UPDATE
    USING ((SELECT public.current_app_is_superuser()) OR (company_id = (SELECT public.current_app_company_id()) AND NOT (SELECT public.current_app_is_client_portal())))
    WITH CHECK ((SELECT public.current_app_is_superuser()) OR (company_id = (SELECT public.current_app_company_id()) AND NOT (SELECT public.current_app_is_client_portal())));
DROP POLICY IF EXISTS monitored_oabs_delete ON monitored_oabs;
CREATE POLICY monitored_oabs_delete ON monitored_oabs FOR DELETE USING (
    (SELECT public.current_app_is_superuser())
    OR (company_id = (SELECT public.current_app_company_id()) AND (SELECT public.current_app_is_company_admin()))
);

-- official_publications (blocked for ClientPortal)
DROP POLICY IF EXISTS official_publications_select ON official_publications;
CREATE POLICY official_publications_select ON official_publications FOR SELECT USING (
    (SELECT public.current_app_is_superuser())
    OR (company_id = (SELECT public.current_app_company_id()) AND NOT (SELECT public.current_app_is_client_portal()))
);
DROP POLICY IF EXISTS official_publications_insert ON official_publications;
CREATE POLICY official_publications_insert ON official_publications FOR INSERT WITH CHECK (
    (SELECT public.current_app_is_superuser())
    OR (company_id = (SELECT public.current_app_company_id()) AND NOT (SELECT public.current_app_is_client_portal()))
);
DROP POLICY IF EXISTS official_publications_update ON official_publications;
CREATE POLICY official_publications_update ON official_publications FOR UPDATE
    USING ((SELECT public.current_app_is_superuser()) OR (company_id = (SELECT public.current_app_company_id()) AND NOT (SELECT public.current_app_is_client_portal())))
    WITH CHECK ((SELECT public.current_app_is_superuser()) OR (company_id = (SELECT public.current_app_company_id()) AND NOT (SELECT public.current_app_is_client_portal())));
DROP POLICY IF EXISTS official_publications_delete ON official_publications;
CREATE POLICY official_publications_delete ON official_publications FOR DELETE USING (
    (SELECT public.current_app_is_superuser())
    OR (company_id = (SELECT public.current_app_company_id()) AND (SELECT public.current_app_is_company_admin()))
);

-- ============================================================================
-- 5. Documents & Contracts policies
-- ============================================================================

-- document_templates (blocked for ClientPortal)
DROP POLICY IF EXISTS document_templates_select ON document_templates;
CREATE POLICY document_templates_select ON document_templates FOR SELECT USING (
    (SELECT public.current_app_is_superuser())
    OR (company_id = (SELECT public.current_app_company_id()) AND NOT (SELECT public.current_app_is_client_portal()))
);
DROP POLICY IF EXISTS document_templates_insert ON document_templates;
CREATE POLICY document_templates_insert ON document_templates FOR INSERT WITH CHECK (
    (SELECT public.current_app_is_superuser())
    OR (company_id = (SELECT public.current_app_company_id()) AND NOT (SELECT public.current_app_is_client_portal()))
);
DROP POLICY IF EXISTS document_templates_update ON document_templates;
CREATE POLICY document_templates_update ON document_templates FOR UPDATE
    USING ((SELECT public.current_app_is_superuser()) OR (company_id = (SELECT public.current_app_company_id()) AND NOT (SELECT public.current_app_is_client_portal())))
    WITH CHECK ((SELECT public.current_app_is_superuser()) OR (company_id = (SELECT public.current_app_company_id()) AND NOT (SELECT public.current_app_is_client_portal())));
DROP POLICY IF EXISTS document_templates_delete ON document_templates;
CREATE POLICY document_templates_delete ON document_templates FOR DELETE USING (
    (SELECT public.current_app_is_superuser())
    OR (company_id = (SELECT public.current_app_company_id()) AND (SELECT public.current_app_is_company_admin()))
);

-- documents (ClientPortal: SELECT visible_in_portal=TRUE non-confidential own client; INSERT own upload only)
DROP POLICY IF EXISTS documents_select ON documents;
CREATE POLICY documents_select ON documents FOR SELECT USING (
    (SELECT public.current_app_is_superuser())
    OR (
        company_id = (SELECT public.current_app_company_id())
        AND (
            NOT (SELECT public.current_app_is_client_portal())
            OR (
                visible_in_portal = TRUE
                AND is_deleted = FALSE
                AND confidentiality IN ('público', 'interno')
                AND public.current_app_is_portal_client(client_id)
            )
        )
    )
);
DROP POLICY IF EXISTS documents_insert ON documents;
CREATE POLICY documents_insert ON documents FOR INSERT WITH CHECK (
    (SELECT public.current_app_is_superuser())
    OR (
        company_id = (SELECT public.current_app_company_id())
        AND (
            NOT (SELECT public.current_app_is_client_portal())
            OR (
                uploaded_by_client = TRUE
                AND confidentiality IN ('público', 'interno')
                AND public.current_app_is_portal_client(client_id)
            )
        )
    )
);
DROP POLICY IF EXISTS documents_update ON documents;
CREATE POLICY documents_update ON documents FOR UPDATE
    USING ((SELECT public.current_app_is_superuser()) OR (company_id = (SELECT public.current_app_company_id()) AND NOT (SELECT public.current_app_is_client_portal())))
    WITH CHECK ((SELECT public.current_app_is_superuser()) OR (company_id = (SELECT public.current_app_company_id()) AND NOT (SELECT public.current_app_is_client_portal())));
DROP POLICY IF EXISTS documents_delete ON documents;
CREATE POLICY documents_delete ON documents FOR DELETE USING (
    (SELECT public.current_app_is_superuser())
    OR (company_id = (SELECT public.current_app_company_id()) AND (SELECT public.current_app_is_company_admin()))
);

-- contract_documents (ClientPortal: SELECT own client portal-visible non-confidential contracts)
DROP POLICY IF EXISTS contract_documents_select ON contract_documents;
CREATE POLICY contract_documents_select ON contract_documents FOR SELECT USING (
    (SELECT public.current_app_is_superuser())
    OR (
        company_id = (SELECT public.current_app_company_id())
        AND (
            NOT (SELECT public.current_app_is_client_portal())
            OR (
                visible_in_portal = TRUE
                AND is_deleted = FALSE
                AND confidentiality_level IN ('público', 'interno')
                AND public.current_app_is_portal_client(client_id)
            )
        )
    )
);
DROP POLICY IF EXISTS contract_documents_insert ON contract_documents;
CREATE POLICY contract_documents_insert ON contract_documents FOR INSERT WITH CHECK (
    (SELECT public.current_app_is_superuser())
    OR (company_id = (SELECT public.current_app_company_id()) AND NOT (SELECT public.current_app_is_client_portal()))
);
DROP POLICY IF EXISTS contract_documents_update ON contract_documents;
CREATE POLICY contract_documents_update ON contract_documents FOR UPDATE
    USING ((SELECT public.current_app_is_superuser()) OR (company_id = (SELECT public.current_app_company_id()) AND NOT (SELECT public.current_app_is_client_portal())))
    WITH CHECK ((SELECT public.current_app_is_superuser()) OR (company_id = (SELECT public.current_app_company_id()) AND NOT (SELECT public.current_app_is_client_portal())));
DROP POLICY IF EXISTS contract_documents_delete ON contract_documents;
CREATE POLICY contract_documents_delete ON contract_documents FOR DELETE USING (
    (SELECT public.current_app_is_superuser())
    OR (company_id = (SELECT public.current_app_company_id()) AND (SELECT public.current_app_is_company_admin()))
);

-- document_comments (blocked for ClientPortal)
DROP POLICY IF EXISTS document_comments_select ON document_comments;
CREATE POLICY document_comments_select ON document_comments FOR SELECT USING (
    (SELECT public.current_app_is_superuser())
    OR (company_id = (SELECT public.current_app_company_id()) AND NOT (SELECT public.current_app_is_client_portal()))
);
DROP POLICY IF EXISTS document_comments_insert ON document_comments;
CREATE POLICY document_comments_insert ON document_comments FOR INSERT WITH CHECK (
    (SELECT public.current_app_is_superuser())
    OR (
        company_id = (SELECT public.current_app_company_id())
        AND NOT (SELECT public.current_app_is_client_portal())
        AND user_id = (SELECT public.current_app_user_id())
    )
);
DROP POLICY IF EXISTS document_comments_update ON document_comments;
CREATE POLICY document_comments_update ON document_comments FOR UPDATE
    USING (
        (SELECT public.current_app_is_superuser())
        OR (company_id = (SELECT public.current_app_company_id()) AND NOT (SELECT public.current_app_is_client_portal()) AND user_id = (SELECT public.current_app_user_id()))
    )
    WITH CHECK (
        (SELECT public.current_app_is_superuser())
        OR (company_id = (SELECT public.current_app_company_id()) AND NOT (SELECT public.current_app_is_client_portal()) AND user_id = (SELECT public.current_app_user_id()))
    );
DROP POLICY IF EXISTS document_comments_delete ON document_comments;
CREATE POLICY document_comments_delete ON document_comments FOR DELETE USING (
    (SELECT public.current_app_is_superuser())
    OR (
        company_id = (SELECT public.current_app_company_id())
        AND NOT (SELECT public.current_app_is_client_portal())
        AND ((SELECT public.current_app_is_company_admin()) OR user_id = (SELECT public.current_app_user_id()))
    )
);

-- document_requests (ClientPortal: SELECT + UPDATE upload status='enviado_cliente' on own requests)
DROP POLICY IF EXISTS document_requests_select ON document_requests;
CREATE POLICY document_requests_select ON document_requests FOR SELECT USING (
    (SELECT public.current_app_is_superuser())
    OR (
        company_id = (SELECT public.current_app_company_id())
        AND (
            NOT (SELECT public.current_app_is_client_portal())
            OR public.current_app_is_portal_client(client_id)
        )
    )
);
DROP POLICY IF EXISTS document_requests_insert ON document_requests;
CREATE POLICY document_requests_insert ON document_requests FOR INSERT WITH CHECK (
    (SELECT public.current_app_is_superuser())
    OR (company_id = (SELECT public.current_app_company_id()) AND NOT (SELECT public.current_app_is_client_portal()))
);
DROP POLICY IF EXISTS document_requests_update ON document_requests;
CREATE POLICY document_requests_update ON document_requests FOR UPDATE
    USING (
        (SELECT public.current_app_is_superuser())
        OR (
            company_id = (SELECT public.current_app_company_id())
            AND (
                NOT (SELECT public.current_app_is_client_portal())
                OR (
                    public.current_app_is_portal_client(client_id)
                    AND status IN ('pendente', 'enviado_cliente', 'recusado')
                )
            )
        )
    )
    WITH CHECK (
        (SELECT public.current_app_is_superuser())
        OR (
            company_id = (SELECT public.current_app_company_id())
            AND (
                NOT (SELECT public.current_app_is_client_portal())
                OR (
                    public.current_app_is_portal_client(client_id)
                    AND status = 'enviado_cliente'
                )
            )
        )
    );
DROP POLICY IF EXISTS document_requests_delete ON document_requests;
CREATE POLICY document_requests_delete ON document_requests FOR DELETE USING (
    (SELECT public.current_app_is_superuser())
    OR (company_id = (SELECT public.current_app_company_id()) AND (SELECT public.current_app_is_company_admin()))
);

-- ============================================================================
-- 6. Finance & Settings policies
-- ============================================================================

-- fee_agreements (blocked for ClientPortal)
DROP POLICY IF EXISTS fee_agreements_select ON fee_agreements;
CREATE POLICY fee_agreements_select ON fee_agreements FOR SELECT USING (
    (SELECT public.current_app_is_superuser())
    OR (company_id = (SELECT public.current_app_company_id()) AND NOT (SELECT public.current_app_is_client_portal()))
);
DROP POLICY IF EXISTS fee_agreements_insert ON fee_agreements;
CREATE POLICY fee_agreements_insert ON fee_agreements FOR INSERT WITH CHECK (
    (SELECT public.current_app_is_superuser())
    OR (
        company_id = (SELECT public.current_app_company_id())
        AND (SELECT public.current_app_company_role()) IN ('admin', 'socio', 'financeiro')
    )
);
DROP POLICY IF EXISTS fee_agreements_update ON fee_agreements;
CREATE POLICY fee_agreements_update ON fee_agreements FOR UPDATE
    USING (
        (SELECT public.current_app_is_superuser())
        OR (company_id = (SELECT public.current_app_company_id()) AND (SELECT public.current_app_company_role()) IN ('admin', 'socio', 'financeiro'))
    )
    WITH CHECK (
        (SELECT public.current_app_is_superuser())
        OR (company_id = (SELECT public.current_app_company_id()) AND (SELECT public.current_app_company_role()) IN ('admin', 'socio', 'financeiro'))
    );
DROP POLICY IF EXISTS fee_agreements_delete ON fee_agreements;
CREATE POLICY fee_agreements_delete ON fee_agreements FOR DELETE USING (
    (SELECT public.current_app_is_superuser())
    OR (company_id = (SELECT public.current_app_company_id()) AND (SELECT public.current_app_is_company_admin()))
);

-- financial_transactions (ClientPortal: SELECT own client non-deleted invoices/receivables only)
DROP POLICY IF EXISTS financial_transactions_select ON financial_transactions;
CREATE POLICY financial_transactions_select ON financial_transactions FOR SELECT USING (
    (SELECT public.current_app_is_superuser())
    OR (
        company_id = (SELECT public.current_app_company_id())
        AND (
            NOT (SELECT public.current_app_is_client_portal())
            OR (
                is_deleted = FALSE
                AND transaction_type IN ('receita_honorario', 'receita_exito', 'receita_sucumbencia', 'reembolso_custa')
                AND public.current_app_is_portal_client(client_id)
            )
        )
    )
);
DROP POLICY IF EXISTS financial_transactions_insert ON financial_transactions;
CREATE POLICY financial_transactions_insert ON financial_transactions FOR INSERT WITH CHECK (
    (SELECT public.current_app_is_superuser())
    OR (company_id = (SELECT public.current_app_company_id()) AND NOT (SELECT public.current_app_is_client_portal()))
);
DROP POLICY IF EXISTS financial_transactions_update ON financial_transactions;
CREATE POLICY financial_transactions_update ON financial_transactions FOR UPDATE
    USING ((SELECT public.current_app_is_superuser()) OR (company_id = (SELECT public.current_app_company_id()) AND NOT (SELECT public.current_app_is_client_portal())))
    WITH CHECK ((SELECT public.current_app_is_superuser()) OR (company_id = (SELECT public.current_app_company_id()) AND NOT (SELECT public.current_app_is_client_portal())));
DROP POLICY IF EXISTS financial_transactions_delete ON financial_transactions;
CREATE POLICY financial_transactions_delete ON financial_transactions FOR DELETE USING (
    (SELECT public.current_app_is_superuser())
    OR (company_id = (SELECT public.current_app_company_id()) AND (SELECT public.current_app_company_role()) IN ('admin', 'socio', 'financeiro'))
);

-- time_entries (blocked for ClientPortal)
DROP POLICY IF EXISTS time_entries_select ON time_entries;
CREATE POLICY time_entries_select ON time_entries FOR SELECT USING (
    (SELECT public.current_app_is_superuser())
    OR (company_id = (SELECT public.current_app_company_id()) AND NOT (SELECT public.current_app_is_client_portal()))
);
DROP POLICY IF EXISTS time_entries_insert ON time_entries;
CREATE POLICY time_entries_insert ON time_entries FOR INSERT WITH CHECK (
    (SELECT public.current_app_is_superuser())
    OR (company_id = (SELECT public.current_app_company_id()) AND NOT (SELECT public.current_app_is_client_portal()))
);
DROP POLICY IF EXISTS time_entries_update ON time_entries;
CREATE POLICY time_entries_update ON time_entries FOR UPDATE
    USING (
        (SELECT public.current_app_is_superuser())
        OR (
            company_id = (SELECT public.current_app_company_id())
            AND NOT (SELECT public.current_app_is_client_portal())
            AND (
                (SELECT public.current_app_company_role()) IN ('admin', 'socio', 'financeiro')
                OR user_id = (SELECT public.current_app_user_id())
            )
        )
    )
    WITH CHECK (
        (SELECT public.current_app_is_superuser())
        OR (
            company_id = (SELECT public.current_app_company_id())
            AND NOT (SELECT public.current_app_is_client_portal())
            AND (
                (SELECT public.current_app_company_role()) IN ('admin', 'socio', 'financeiro')
                OR user_id = (SELECT public.current_app_user_id())
            )
        )
    );
DROP POLICY IF EXISTS time_entries_delete ON time_entries;
CREATE POLICY time_entries_delete ON time_entries FOR DELETE USING (
    (SELECT public.current_app_is_superuser())
    OR (company_id = (SELECT public.current_app_company_id()) AND (SELECT public.current_app_company_role()) IN ('admin', 'socio', 'financeiro'))
);

-- user_access_levels (blocked for ClientPortal; staff read own, admins manage all)
DROP POLICY IF EXISTS user_access_levels_select ON user_access_levels;
CREATE POLICY user_access_levels_select ON user_access_levels FOR SELECT USING (
    (SELECT public.current_app_is_superuser())
    OR (
        company_id = (SELECT public.current_app_company_id())
        AND NOT (SELECT public.current_app_is_client_portal())
        AND (
            (SELECT public.current_app_is_company_admin())
            OR user_id = (SELECT public.current_app_user_id())
        )
    )
);
DROP POLICY IF EXISTS user_access_levels_insert ON user_access_levels;
CREATE POLICY user_access_levels_insert ON user_access_levels FOR INSERT WITH CHECK (
    (SELECT public.current_app_is_superuser())
    OR (company_id = (SELECT public.current_app_company_id()) AND (SELECT public.current_app_is_company_admin()))
);
DROP POLICY IF EXISTS user_access_levels_update ON user_access_levels;
CREATE POLICY user_access_levels_update ON user_access_levels FOR UPDATE
    USING ((SELECT public.current_app_is_superuser()) OR (company_id = (SELECT public.current_app_company_id()) AND (SELECT public.current_app_is_company_admin())))
    WITH CHECK ((SELECT public.current_app_is_superuser()) OR (company_id = (SELECT public.current_app_company_id()) AND (SELECT public.current_app_is_company_admin())));
DROP POLICY IF EXISTS user_access_levels_delete ON user_access_levels;
CREATE POLICY user_access_levels_delete ON user_access_levels FOR DELETE USING (
    (SELECT public.current_app_is_superuser())
    OR (company_id = (SELECT public.current_app_company_id()) AND (SELECT public.current_app_is_company_admin()))
);

-- ai_provider_configs (admin-only; blocked for ClientPortal)
DROP POLICY IF EXISTS ai_provider_configs_select ON ai_provider_configs;
CREATE POLICY ai_provider_configs_select ON ai_provider_configs FOR SELECT USING (
    (SELECT public.current_app_is_superuser())
    OR (company_id = (SELECT public.current_app_company_id()) AND (SELECT public.current_app_is_company_admin()))
);
DROP POLICY IF EXISTS ai_provider_configs_insert ON ai_provider_configs;
CREATE POLICY ai_provider_configs_insert ON ai_provider_configs FOR INSERT WITH CHECK (
    (SELECT public.current_app_is_superuser())
    OR (company_id = (SELECT public.current_app_company_id()) AND (SELECT public.current_app_is_company_admin()))
);
DROP POLICY IF EXISTS ai_provider_configs_update ON ai_provider_configs;
CREATE POLICY ai_provider_configs_update ON ai_provider_configs FOR UPDATE
    USING ((SELECT public.current_app_is_superuser()) OR (company_id = (SELECT public.current_app_company_id()) AND (SELECT public.current_app_is_company_admin())))
    WITH CHECK ((SELECT public.current_app_is_superuser()) OR (company_id = (SELECT public.current_app_company_id()) AND (SELECT public.current_app_is_company_admin())));
DROP POLICY IF EXISTS ai_provider_configs_delete ON ai_provider_configs;
CREATE POLICY ai_provider_configs_delete ON ai_provider_configs FOR DELETE USING (
    (SELECT public.current_app_is_superuser())
    OR (company_id = (SELECT public.current_app_company_id()) AND (SELECT public.current_app_is_company_admin()))
);

-- integration_settings (admin-only; blocked for ClientPortal)
DROP POLICY IF EXISTS integration_settings_select ON integration_settings;
CREATE POLICY integration_settings_select ON integration_settings FOR SELECT USING (
    (SELECT public.current_app_is_superuser())
    OR (company_id = (SELECT public.current_app_company_id()) AND (SELECT public.current_app_is_company_admin()))
);
DROP POLICY IF EXISTS integration_settings_insert ON integration_settings;
CREATE POLICY integration_settings_insert ON integration_settings FOR INSERT WITH CHECK (
    (SELECT public.current_app_is_superuser())
    OR (company_id = (SELECT public.current_app_company_id()) AND (SELECT public.current_app_is_company_admin()))
);
DROP POLICY IF EXISTS integration_settings_update ON integration_settings;
CREATE POLICY integration_settings_update ON integration_settings FOR UPDATE
    USING ((SELECT public.current_app_is_superuser()) OR (company_id = (SELECT public.current_app_company_id()) AND (SELECT public.current_app_is_company_admin())))
    WITH CHECK ((SELECT public.current_app_is_superuser()) OR (company_id = (SELECT public.current_app_company_id()) AND (SELECT public.current_app_is_company_admin())));
DROP POLICY IF EXISTS integration_settings_delete ON integration_settings;
CREATE POLICY integration_settings_delete ON integration_settings FOR DELETE USING (
    (SELECT public.current_app_is_superuser())
    OR (company_id = (SELECT public.current_app_company_id()) AND (SELECT public.current_app_is_company_admin()))
);

-- ============================================================================
-- 7. Training policies (blocked for ClientPortal; NULL company_id = shared read)
-- ============================================================================

-- exam_contests
DROP POLICY IF EXISTS exam_contests_select ON exam_contests;
CREATE POLICY exam_contests_select ON exam_contests FOR SELECT USING (
    (SELECT public.current_app_is_superuser())
    OR (
        (company_id IS NULL OR company_id = (SELECT public.current_app_company_id()))
        AND (SELECT public.current_app_company_id()) IS NOT NULL
        AND NOT (SELECT public.current_app_is_client_portal())
    )
);
DROP POLICY IF EXISTS exam_contests_insert ON exam_contests;
CREATE POLICY exam_contests_insert ON exam_contests FOR INSERT WITH CHECK (
    (SELECT public.current_app_is_superuser())
    OR (
        company_id = (SELECT public.current_app_company_id())
        AND (SELECT public.current_app_company_role()) IN ('admin', 'socio', 'admin_estudos')
    )
);
DROP POLICY IF EXISTS exam_contests_update ON exam_contests;
CREATE POLICY exam_contests_update ON exam_contests FOR UPDATE
    USING ((SELECT public.current_app_is_superuser()) OR (company_id = (SELECT public.current_app_company_id()) AND (SELECT public.current_app_company_role()) IN ('admin', 'socio', 'admin_estudos')))
    WITH CHECK ((SELECT public.current_app_is_superuser()) OR (company_id = (SELECT public.current_app_company_id()) AND (SELECT public.current_app_company_role()) IN ('admin', 'socio', 'admin_estudos')));
DROP POLICY IF EXISTS exam_contests_delete ON exam_contests;
CREATE POLICY exam_contests_delete ON exam_contests FOR DELETE USING (
    (SELECT public.current_app_is_superuser())
    OR (company_id = (SELECT public.current_app_company_id()) AND (SELECT public.current_app_company_role()) IN ('admin', 'socio', 'admin_estudos'))
);

-- questions
DROP POLICY IF EXISTS questions_select ON questions;
CREATE POLICY questions_select ON questions FOR SELECT USING (
    (SELECT public.current_app_is_superuser())
    OR (
        (company_id IS NULL OR company_id = (SELECT public.current_app_company_id()))
        AND (SELECT public.current_app_company_id()) IS NOT NULL
        AND NOT (SELECT public.current_app_is_client_portal())
    )
);
DROP POLICY IF EXISTS questions_insert ON questions;
CREATE POLICY questions_insert ON questions FOR INSERT WITH CHECK (
    (SELECT public.current_app_is_superuser())
    OR (company_id = (SELECT public.current_app_company_id()) AND (SELECT public.current_app_company_role()) IN ('admin', 'socio', 'admin_estudos'))
);
DROP POLICY IF EXISTS questions_update ON questions;
CREATE POLICY questions_update ON questions FOR UPDATE
    USING ((SELECT public.current_app_is_superuser()) OR (company_id = (SELECT public.current_app_company_id()) AND (SELECT public.current_app_company_role()) IN ('admin', 'socio', 'admin_estudos')))
    WITH CHECK ((SELECT public.current_app_is_superuser()) OR (company_id = (SELECT public.current_app_company_id()) AND (SELECT public.current_app_company_role()) IN ('admin', 'socio', 'admin_estudos')));
DROP POLICY IF EXISTS questions_delete ON questions;
CREATE POLICY questions_delete ON questions FOR DELETE USING (
    (SELECT public.current_app_is_superuser())
    OR (company_id = (SELECT public.current_app_company_id()) AND (SELECT public.current_app_company_role()) IN ('admin', 'socio', 'admin_estudos'))
);

-- question_options
DROP POLICY IF EXISTS question_options_select ON question_options;
CREATE POLICY question_options_select ON question_options FOR SELECT USING (
    (SELECT public.current_app_is_superuser())
    OR (
        (company_id IS NULL OR company_id = (SELECT public.current_app_company_id()))
        AND (SELECT public.current_app_company_id()) IS NOT NULL
        AND NOT (SELECT public.current_app_is_client_portal())
    )
);
DROP POLICY IF EXISTS question_options_insert ON question_options;
CREATE POLICY question_options_insert ON question_options FOR INSERT WITH CHECK (
    (SELECT public.current_app_is_superuser())
    OR (company_id = (SELECT public.current_app_company_id()) AND (SELECT public.current_app_company_role()) IN ('admin', 'socio', 'admin_estudos'))
);
DROP POLICY IF EXISTS question_options_update ON question_options;
CREATE POLICY question_options_update ON question_options FOR UPDATE
    USING ((SELECT public.current_app_is_superuser()) OR (company_id = (SELECT public.current_app_company_id()) AND (SELECT public.current_app_company_role()) IN ('admin', 'socio', 'admin_estudos')))
    WITH CHECK ((SELECT public.current_app_is_superuser()) OR (company_id = (SELECT public.current_app_company_id()) AND (SELECT public.current_app_company_role()) IN ('admin', 'socio', 'admin_estudos')));
DROP POLICY IF EXISTS question_options_delete ON question_options;
CREATE POLICY question_options_delete ON question_options FOR DELETE USING (
    (SELECT public.current_app_is_superuser())
    OR (company_id = (SELECT public.current_app_company_id()) AND (SELECT public.current_app_company_role()) IN ('admin', 'socio', 'admin_estudos'))
);

-- question_answers (rubrics & user-submitted selections)
DROP POLICY IF EXISTS question_answers_select ON question_answers;
CREATE POLICY question_answers_select ON question_answers FOR SELECT USING (
    (SELECT public.current_app_is_superuser())
    OR (
        (company_id IS NULL OR company_id = (SELECT public.current_app_company_id()))
        AND (SELECT public.current_app_company_id()) IS NOT NULL
        AND NOT (SELECT public.current_app_is_client_portal())
        AND (
            user_id IS NULL
            OR user_id = (SELECT public.current_app_user_id())
            OR (SELECT public.current_app_company_role()) IN ('admin', 'socio', 'admin_estudos')
        )
    )
);
DROP POLICY IF EXISTS question_answers_insert ON question_answers;
CREATE POLICY question_answers_insert ON question_answers FOR INSERT WITH CHECK (
    (SELECT public.current_app_is_superuser())
    OR (
        company_id = (SELECT public.current_app_company_id())
        AND NOT (SELECT public.current_app_is_client_portal())
        AND (
            (user_id IS NULL AND (SELECT public.current_app_company_role()) IN ('admin', 'socio', 'admin_estudos'))
            OR user_id = (SELECT public.current_app_user_id())
        )
    )
);
DROP POLICY IF EXISTS question_answers_update ON question_answers;
CREATE POLICY question_answers_update ON question_answers FOR UPDATE
    USING ((SELECT public.current_app_is_superuser()) OR (company_id = (SELECT public.current_app_company_id()) AND (SELECT public.current_app_company_role()) IN ('admin', 'socio', 'admin_estudos')))
    WITH CHECK ((SELECT public.current_app_is_superuser()) OR (company_id = (SELECT public.current_app_company_id()) AND (SELECT public.current_app_company_role()) IN ('admin', 'socio', 'admin_estudos')));
DROP POLICY IF EXISTS question_answers_delete ON question_answers;
CREATE POLICY question_answers_delete ON question_answers FOR DELETE USING (
    (SELECT public.current_app_is_superuser())
    OR (company_id = (SELECT public.current_app_company_id()) AND (SELECT public.current_app_company_role()) IN ('admin', 'socio', 'admin_estudos'))
);

-- study_trails
DROP POLICY IF EXISTS study_trails_select ON study_trails;
CREATE POLICY study_trails_select ON study_trails FOR SELECT USING (
    (SELECT public.current_app_is_superuser())
    OR (
        (company_id IS NULL OR company_id = (SELECT public.current_app_company_id()))
        AND (SELECT public.current_app_company_id()) IS NOT NULL
        AND NOT (SELECT public.current_app_is_client_portal())
    )
);
DROP POLICY IF EXISTS study_trails_insert ON study_trails;
CREATE POLICY study_trails_insert ON study_trails FOR INSERT WITH CHECK (
    (SELECT public.current_app_is_superuser())
    OR (company_id = (SELECT public.current_app_company_id()) AND (SELECT public.current_app_company_role()) IN ('admin', 'socio', 'admin_estudos'))
);
DROP POLICY IF EXISTS study_trails_update ON study_trails;
CREATE POLICY study_trails_update ON study_trails FOR UPDATE
    USING ((SELECT public.current_app_is_superuser()) OR (company_id = (SELECT public.current_app_company_id()) AND (SELECT public.current_app_company_role()) IN ('admin', 'socio', 'admin_estudos')))
    WITH CHECK ((SELECT public.current_app_is_superuser()) OR (company_id = (SELECT public.current_app_company_id()) AND (SELECT public.current_app_company_role()) IN ('admin', 'socio', 'admin_estudos')));
DROP POLICY IF EXISTS study_trails_delete ON study_trails;
CREATE POLICY study_trails_delete ON study_trails FOR DELETE USING (
    (SELECT public.current_app_is_superuser())
    OR (company_id = (SELECT public.current_app_company_id()) AND (SELECT public.current_app_company_role()) IN ('admin', 'socio', 'admin_estudos'))
);

-- user_progress (blocked for ClientPortal; users read/insert own, admins/admin_estudos read all)
DROP POLICY IF EXISTS user_progress_select ON user_progress;
CREATE POLICY user_progress_select ON user_progress FOR SELECT USING (
    (SELECT public.current_app_is_superuser())
    OR (
        company_id = (SELECT public.current_app_company_id())
        AND NOT (SELECT public.current_app_is_client_portal())
        AND (
            user_id = (SELECT public.current_app_user_id())
            OR (SELECT public.current_app_company_role()) IN ('admin', 'socio', 'admin_estudos')
        )
    )
);
DROP POLICY IF EXISTS user_progress_insert ON user_progress;
CREATE POLICY user_progress_insert ON user_progress FOR INSERT WITH CHECK (
    (SELECT public.current_app_is_superuser())
    OR (
        company_id = (SELECT public.current_app_company_id())
        AND NOT (SELECT public.current_app_is_client_portal())
        AND user_id = (SELECT public.current_app_user_id())
    )
);
DROP POLICY IF EXISTS user_progress_update ON user_progress;
CREATE POLICY user_progress_update ON user_progress FOR UPDATE
    USING ((SELECT public.current_app_is_superuser()))
    WITH CHECK ((SELECT public.current_app_is_superuser()));
DROP POLICY IF EXISTS user_progress_delete ON user_progress;
CREATE POLICY user_progress_delete ON user_progress FOR DELETE USING (
    (SELECT public.current_app_is_superuser())
);
