-- ============================================================================
-- Migration: 0001_create_legal_core_and_crm.sql
-- Context: Legal
-- Description: Creates core legal CRM, case management, movement timeline,
--              tasks, comments, deadlines, court holidays, monitored OABs,
--              and official publications tables with normalized foreign keys,
--              native PostgreSQL types, check constraints, and soft deletes.
-- Database Target: PostgreSQL ONLY (Current application design supports PostgreSQL exclusively).
-- ============================================================================

-- 1. Clients (Client.jsonc)
CREATE TABLE IF NOT EXISTS clients (
    id BIGSERIAL PRIMARY KEY,
    creation_timestamp TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    company_id BIGINT NOT NULL REFERENCES companies (id) ON DELETE CASCADE,
    portal_user_id BIGINT NULL REFERENCES users (id) ON DELETE SET NULL,
    person_type TEXT NOT NULL DEFAULT 'PF',
    name TEXT NOT NULL,
    trade_name TEXT NULL,
    registration_status TEXT NULL,
    document_number TEXT NULL,
    email TEXT NULL,
    phone TEXT NULL,
    zip_code TEXT NULL,
    street TEXT NULL,
    address_number TEXT NULL,
    neighborhood TEXT NULL,
    city TEXT NULL,
    state TEXT NULL,
    status TEXT NOT NULL DEFAULT 'ativo',
    responsible_user_id BIGINT NULL REFERENCES users (id) ON DELETE SET NULL,
    notes TEXT NULL,
    is_deleted BOOLEAN NOT NULL DEFAULT FALSE,
    deleted_at TIMESTAMPTZ NULL,
    CONSTRAINT ck_clients_person_type CHECK (person_type IN ('PF', 'PJ')),
    CONSTRAINT ck_clients_status CHECK (status IN ('ativo', 'prospect', 'inativo'))
);

CREATE INDEX IF NOT EXISTS ix_clients_company_active
    ON clients (company_id, is_deleted, name);
CREATE INDEX IF NOT EXISTS ix_clients_portal_user
    ON clients (company_id, portal_user_id)
    WHERE portal_user_id IS NOT NULL AND is_deleted = FALSE;
CREATE INDEX IF NOT EXISTS ix_clients_document_number
    ON clients (company_id, document_number)
    WHERE document_number IS NOT NULL AND is_deleted = FALSE;
CREATE INDEX IF NOT EXISTS ix_clients_responsible_user
    ON clients (company_id, responsible_user_id)
    WHERE responsible_user_id IS NOT NULL;

-- 2. Legal Cases (LegalCase.jsonc)
CREATE TABLE IF NOT EXISTS legal_cases (
    id BIGSERIAL PRIMARY KEY,
    creation_timestamp TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    company_id BIGINT NOT NULL REFERENCES companies (id) ON DELETE CASCADE,
    client_id BIGINT NOT NULL REFERENCES clients (id) ON DELETE RESTRICT,
    title TEXT NOT NULL,
    case_type TEXT NOT NULL DEFAULT 'contencioso',
    cnj_number TEXT NULL,
    practice_area TEXT NOT NULL DEFAULT 'Cível',
    court_or_organ TEXT NULL,
    opposing_party TEXT NULL,
    case_value NUMERIC(18,2) NULL,
    status TEXT NOT NULL DEFAULT 'ativo',
    risk_level TEXT NOT NULL DEFAULT 'nao_avaliado',
    provisioned_value NUMERIC(18,2) NULL,
    outcome_status TEXT NOT NULL DEFAULT 'em_andamento',
    confidentiality_level TEXT NOT NULL DEFAULT 'interno',
    responsible_user_id BIGINT NULL REFERENCES users (id) ON DELETE SET NULL,
    description TEXT NULL,
    visible_in_portal BOOLEAN NOT NULL DEFAULT FALSE,
    client_friendly_summary TEXT NULL,
    is_deleted BOOLEAN NOT NULL DEFAULT FALSE,
    deleted_at TIMESTAMPTZ NULL,
    CONSTRAINT ck_legal_cases_case_type CHECK (case_type IN ('contencioso', 'consultivo', 'contrato')),
    CONSTRAINT ck_legal_cases_practice_area CHECK (practice_area IN ('Cível', 'Trabalhista', 'Previdenciário', 'Tributário', 'Societário', 'Família', 'Imobiliário', 'Outro')),
    CONSTRAINT ck_legal_cases_status CHECK (status IN ('ativo', 'suspenso', 'encerrado', 'arquivado')),
    CONSTRAINT ck_legal_cases_risk_level CHECK (risk_level IN ('nao_avaliado', 'remoto', 'possivel', 'provavel')),
    CONSTRAINT ck_legal_cases_outcome_status CHECK (outcome_status IN ('em_andamento', 'ganho', 'acordo', 'perdido', 'extinto_sem_merito')),
    CONSTRAINT ck_legal_cases_confidentiality_level CHECK (confidentiality_level IN ('público', 'interno', 'confidencial', 'restrito'))
);

CREATE INDEX IF NOT EXISTS ix_legal_cases_company_status
    ON legal_cases (company_id, is_deleted, status);
CREATE INDEX IF NOT EXISTS ix_legal_cases_client
    ON legal_cases (company_id, client_id)
    WHERE is_deleted = FALSE;
CREATE INDEX IF NOT EXISTS ix_legal_cases_cnj
    ON legal_cases (company_id, cnj_number)
    WHERE cnj_number IS NOT NULL AND is_deleted = FALSE;
CREATE INDEX IF NOT EXISTS ix_legal_cases_responsible
    ON legal_cases (company_id, responsible_user_id)
    WHERE responsible_user_id IS NOT NULL;
CREATE INDEX IF NOT EXISTS ix_legal_cases_portal
    ON legal_cases (company_id, client_id, visible_in_portal)
    WHERE visible_in_portal = TRUE AND is_deleted = FALSE;

-- 3. Legal Leads / CRM Intake (LegalLead.jsonc)
CREATE TABLE IF NOT EXISTS legal_leads (
    id BIGSERIAL PRIMARY KEY,
    creation_timestamp TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    company_id BIGINT NOT NULL REFERENCES companies (id) ON DELETE CASCADE,
    name TEXT NOT NULL,
    person_type TEXT NOT NULL DEFAULT 'PF',
    document_number TEXT NULL,
    phone TEXT NULL,
    email TEXT NULL,
    practice_area TEXT NOT NULL DEFAULT 'Cível',
    origin TEXT NOT NULL DEFAULT 'outro',
    stage TEXT NOT NULL DEFAULT 'novo_contato',
    estimated_value NUMERIC(18,2) NULL,
    summary TEXT NULL,
    responsible_user_id BIGINT NULL REFERENCES users (id) ON DELETE SET NULL,
    converted_client_id BIGINT NULL REFERENCES clients (id) ON DELETE SET NULL,
    converted_case_id BIGINT NULL REFERENCES legal_cases (id) ON DELETE SET NULL,
    CONSTRAINT ck_legal_leads_person_type CHECK (person_type IN ('PF', 'PJ')),
    CONSTRAINT ck_legal_leads_practice_area CHECK (practice_area IN ('Cível', 'Trabalhista', 'Previdenciário', 'Tributário', 'Societário', 'Família', 'Imobiliário', 'Outro')),
    CONSTRAINT ck_legal_leads_origin CHECK (origin IN ('indicacao', 'whatsapp', 'site', 'redes_sociais', 'outro')),
    CONSTRAINT ck_legal_leads_stage CHECK (stage IN ('novo_contato', 'em_triagem', 'proposta_enviada', 'fechado', 'arquivado'))
);

CREATE INDEX IF NOT EXISTS ix_legal_leads_company_stage
    ON legal_leads (company_id, stage, creation_timestamp DESC);
CREATE INDEX IF NOT EXISTS ix_legal_leads_responsible
    ON legal_leads (company_id, responsible_user_id)
    WHERE responsible_user_id IS NOT NULL;

-- 4. Case Movements (CaseMovement.jsonc)
CREATE TABLE IF NOT EXISTS case_movements (
    id BIGSERIAL PRIMARY KEY,
    creation_timestamp TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    company_id BIGINT NOT NULL REFERENCES companies (id) ON DELETE CASCADE,
    case_id BIGINT NOT NULL REFERENCES legal_cases (id) ON DELETE CASCADE,
    movement_code TEXT NULL,
    movement_name TEXT NOT NULL,
    movement_date TIMESTAMPTZ NOT NULL,
    complements_text TEXT NULL,
    source TEXT NOT NULL DEFAULT 'datajud',
    external_hash TEXT NULL,
    visible_in_portal BOOLEAN NOT NULL DEFAULT FALSE,
    client_friendly_text TEXT NULL,
    CONSTRAINT ck_case_movements_source CHECK (source IN ('datajud', 'manual'))
);

CREATE INDEX IF NOT EXISTS ix_case_movements_case_date
    ON case_movements (company_id, case_id, movement_date DESC);
CREATE UNIQUE INDEX IF NOT EXISTS ux_case_movements_company_case_hash
    ON case_movements (company_id, case_id, external_hash)
    WHERE external_hash IS NOT NULL;

-- 5. Case Tasks (CaseTask.jsonc)
CREATE TABLE IF NOT EXISTS case_tasks (
    id BIGSERIAL PRIMARY KEY,
    creation_timestamp TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    company_id BIGINT NOT NULL REFERENCES companies (id) ON DELETE CASCADE,
    case_id BIGINT NULL REFERENCES legal_cases (id) ON DELETE CASCADE,
    client_id BIGINT NULL REFERENCES clients (id) ON DELETE SET NULL,
    title TEXT NOT NULL,
    description TEXT NULL,
    task_type TEXT NOT NULL DEFAULT 'administrativo',
    priority TEXT NOT NULL DEFAULT 'media',
    status TEXT NOT NULL DEFAULT 'a_fazer',
    due_date DATE NULL,
    assigned_user_id BIGINT NULL REFERENCES users (id) ON DELETE SET NULL,
    confidentiality_level TEXT NOT NULL DEFAULT 'interno',
    completed_at TIMESTAMPTZ NULL,
    completed_by_user_id BIGINT NULL REFERENCES users (id) ON DELETE SET NULL,
    CONSTRAINT ck_case_tasks_task_type CHECK (task_type IN ('peticao', 'pesquisa', 'diligencia', 'revisao', 'atendimento', 'administrativo')),
    CONSTRAINT ck_case_tasks_priority CHECK (priority IN ('baixa', 'media', 'alta', 'critica')),
    CONSTRAINT ck_case_tasks_status CHECK (status IN ('a_fazer', 'em_andamento', 'em_revisao', 'concluida')),
    CONSTRAINT ck_case_tasks_confidentiality_level CHECK (confidentiality_level IN ('público', 'interno', 'confidencial', 'restrito'))
);

CREATE INDEX IF NOT EXISTS ix_case_tasks_company_status_due
    ON case_tasks (company_id, status, due_date);
CREATE INDEX IF NOT EXISTS ix_case_tasks_case
    ON case_tasks (company_id, case_id)
    WHERE case_id IS NOT NULL;
CREATE INDEX IF NOT EXISTS ix_case_tasks_assigned
    ON case_tasks (company_id, assigned_user_id, status)
    WHERE assigned_user_id IS NOT NULL;

-- 6. Case Comments (CaseComment.jsonc)
CREATE TABLE IF NOT EXISTS case_comments (
    id BIGSERIAL PRIMARY KEY,
    creation_timestamp TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    company_id BIGINT NOT NULL REFERENCES companies (id) ON DELETE CASCADE,
    case_id BIGINT NOT NULL REFERENCES legal_cases (id) ON DELETE CASCADE,
    text TEXT NOT NULL,
    user_id BIGINT NOT NULL REFERENCES users (id) ON DELETE CASCADE
);

CREATE INDEX IF NOT EXISTS ix_case_comments_case_created
    ON case_comments (company_id, case_id, creation_timestamp DESC);

-- 7. Legal Deadlines (LegalDeadline.jsonc)
-- Note: FK fk_legal_deadlines_protocol_document -> documents(id) is added in 0002.
CREATE TABLE IF NOT EXISTS legal_deadlines (
    id BIGSERIAL PRIMARY KEY,
    creation_timestamp TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    company_id BIGINT NOT NULL REFERENCES companies (id) ON DELETE CASCADE,
    case_id BIGINT NULL REFERENCES legal_cases (id) ON DELETE CASCADE,
    client_id BIGINT NULL REFERENCES clients (id) ON DELETE SET NULL,
    practice_area TEXT NULL,
    title TEXT NOT NULL,
    description TEXT NULL,
    deadline_type TEXT NOT NULL DEFAULT 'prazo_fatal',
    counting_rule TEXT NOT NULL DEFAULT 'dias_uteis_cpc',
    publication_date DATE NULL,
    days_count INTEGER NULL,
    internal_due_date TIMESTAMPTZ NULL,
    fatal_due_date TIMESTAMPTZ NOT NULL,
    priority TEXT NOT NULL DEFAULT 'media',
    status TEXT NOT NULL DEFAULT 'pendente',
    confidentiality_level TEXT NOT NULL DEFAULT 'interno',
    responsible_user_id BIGINT NULL REFERENCES users (id) ON DELETE SET NULL,
    reviewer_user_id BIGINT NULL REFERENCES users (id) ON DELETE SET NULL,
    location_or_link TEXT NULL,
    completed_at TIMESTAMPTZ NULL,
    completed_by_user_id BIGINT NULL REFERENCES users (id) ON DELETE SET NULL,
    completion_notes TEXT NULL,
    protocol_document_id BIGINT NULL,
    visible_in_portal BOOLEAN NOT NULL DEFAULT FALSE,
    CONSTRAINT ck_legal_deadlines_deadline_type CHECK (deadline_type IN ('prazo_fatal', 'prazo_interno', 'audiencia', 'pericia', 'vencimento_contrato', 'diligencia')),
    CONSTRAINT ck_legal_deadlines_counting_rule CHECK (counting_rule IN ('dias_uteis_cpc', 'dias_uteis_clt', 'dias_corridos', 'data_fixa')),
    CONSTRAINT ck_legal_deadlines_priority CHECK (priority IN ('baixa', 'media', 'alta', 'critica')),
    CONSTRAINT ck_legal_deadlines_status CHECK (status IN ('pendente', 'em_andamento', 'aguardando_revisao', 'cumprido', 'perdido', 'cancelado')),
    CONSTRAINT ck_legal_deadlines_confidentiality_level CHECK (confidentiality_level IN ('público', 'interno', 'confidencial', 'restrito'))
);

CREATE INDEX IF NOT EXISTS ix_legal_deadlines_company_status_fatal
    ON legal_deadlines (company_id, status, fatal_due_date);
CREATE INDEX IF NOT EXISTS ix_legal_deadlines_case
    ON legal_deadlines (company_id, case_id)
    WHERE case_id IS NOT NULL;
CREATE INDEX IF NOT EXISTS ix_legal_deadlines_client_portal
    ON legal_deadlines (company_id, client_id, visible_in_portal, fatal_due_date)
    WHERE visible_in_portal = TRUE;
CREATE INDEX IF NOT EXISTS ix_legal_deadlines_responsible
    ON legal_deadlines (company_id, responsible_user_id)
    WHERE responsible_user_id IS NOT NULL;

-- 8. Court Holidays (CourtHoliday.jsonc; company_id NULL = global holiday)
CREATE TABLE IF NOT EXISTS court_holidays (
    id BIGSERIAL PRIMARY KEY,
    creation_timestamp TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    company_id BIGINT NULL REFERENCES companies (id) ON DELETE CASCADE,
    date DATE NOT NULL,
    name TEXT NOT NULL,
    scope TEXT NOT NULL DEFAULT 'nacional',
    court_name TEXT NULL,
    recurring BOOLEAN NOT NULL DEFAULT TRUE,
    CONSTRAINT ck_court_holidays_scope CHECK (scope IN ('nacional', 'estadual', 'municipal', 'tribunal'))
);

CREATE INDEX IF NOT EXISTS ix_court_holidays_company_date
    ON court_holidays (company_id, date);
CREATE INDEX IF NOT EXISTS ix_court_holidays_global_date
    ON court_holidays (date)
    WHERE company_id IS NULL;

-- 9. Monitored OABs (MonitoredOab.jsonc)
CREATE TABLE IF NOT EXISTS monitored_oabs (
    id BIGSERIAL PRIMARY KEY,
    creation_timestamp TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    company_id BIGINT NOT NULL REFERENCES companies (id) ON DELETE CASCADE,
    lawyer_name TEXT NULL,
    oab_number TEXT NOT NULL,
    oab_uf TEXT NOT NULL,
    active BOOLEAN NOT NULL DEFAULT TRUE,
    last_synced_at TIMESTAMPTZ NULL
);

CREATE UNIQUE INDEX IF NOT EXISTS ux_monitored_oabs_company_number_uf
    ON monitored_oabs (company_id, oab_number, UPPER(oab_uf));

-- 10. Official Publications / DJEN (OfficialPublication.jsonc)
CREATE TABLE IF NOT EXISTS official_publications (
    id BIGSERIAL PRIMARY KEY,
    creation_timestamp TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    company_id BIGINT NOT NULL REFERENCES companies (id) ON DELETE CASCADE,
    external_id TEXT NOT NULL,
    case_id BIGINT NULL REFERENCES legal_cases (id) ON DELETE SET NULL,
    cnj_number TEXT NULL,
    cnj_digits TEXT NULL,
    court_acronym TEXT NULL,
    communication_type TEXT NULL,
    available_date DATE NULL,
    content_text TEXT NULL,
    raw_source_url TEXT NULL,
    lawyer_name TEXT NULL,
    oab_reference TEXT NULL,
    triage_status TEXT NOT NULL DEFAULT 'nova',
    CONSTRAINT ck_official_publications_triage_status CHECK (triage_status IN ('nova', 'lida', 'prazo_criado', 'descartada'))
);

CREATE UNIQUE INDEX IF NOT EXISTS ux_official_publications_company_external
    ON official_publications (company_id, external_id);
CREATE INDEX IF NOT EXISTS ix_official_publications_company_triage_date
    ON official_publications (company_id, triage_status, available_date DESC);
CREATE INDEX IF NOT EXISTS ix_official_publications_cnj_digits
    ON official_publications (company_id, cnj_digits)
    WHERE cnj_digits IS NOT NULL;
