-- ============================================================================
-- Migration: 0002_create_legal_documents_and_contracts.sql
-- Context: Legal
-- Description: Creates document templates, document vault (linked to
--              storage_entry_metadata), contract lifecycle documents,
--              document comments, and client document requests.
--              Also adds the deferred FK from legal_deadlines.protocol_document_id.
-- Database Target: PostgreSQL ONLY (Current application design supports PostgreSQL exclusively).
-- ============================================================================

-- 1. Document Templates (DocumentTemplate.jsonc)
CREATE TABLE IF NOT EXISTS document_templates (
    id BIGSERIAL PRIMARY KEY,
    creation_timestamp TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    company_id BIGINT NOT NULL REFERENCES companies (id) ON DELETE CASCADE,
    title TEXT NOT NULL,
    category TEXT NOT NULL DEFAULT 'outro',
    practice_area TEXT NULL,
    content TEXT NOT NULL,
    version INTEGER NOT NULL DEFAULT 1,
    active BOOLEAN NOT NULL DEFAULT TRUE,
    created_by_user_id BIGINT NULL REFERENCES users (id) ON DELETE SET NULL,
    updated_at TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    CONSTRAINT ck_document_templates_category CHECK (
        category IN (
            'procuracao',
            'contrato_honorarios',
            'hipossuficiencia',
            'peticao_inicial',
            'contestacao',
            'contrato_empresarial',
            'notificacao_extrajudicial',
            'parecer',
            'outro'
        )
    )
);

CREATE INDEX IF NOT EXISTS ix_document_templates_company_category
    ON document_templates (company_id, active, category);

-- 2. Documents / Vault (Document.jsonc)
-- JSON columns: tags_json (JSON array of strings)
CREATE TABLE IF NOT EXISTS documents (
    id BIGSERIAL PRIMARY KEY,
    creation_timestamp TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    company_id BIGINT NOT NULL REFERENCES companies (id) ON DELETE CASCADE,
    title TEXT NOT NULL,
    description TEXT NULL,
    category TEXT NOT NULL,
    confidentiality TEXT NOT NULL DEFAULT 'interno',
    status TEXT NOT NULL DEFAULT 'rascunho',
    client_id BIGINT NULL REFERENCES clients (id) ON DELETE SET NULL,
    case_id BIGINT NULL REFERENCES legal_cases (id) ON DELETE SET NULL,
    storage_entry_id BIGINT NULL REFERENCES storage_entry_metadata (id) ON DELETE SET NULL,
    file_url TEXT NULL,
    file_name TEXT NULL,
    tags_json TEXT NULL,
    expiry_date DATE NULL,
    responsible_user_id BIGINT NULL REFERENCES users (id) ON DELETE SET NULL,
    created_by_user_id BIGINT NULL REFERENCES users (id) ON DELETE SET NULL,
    visible_in_portal BOOLEAN NOT NULL DEFAULT FALSE,
    uploaded_by_client BOOLEAN NOT NULL DEFAULT FALSE,
    is_deleted BOOLEAN NOT NULL DEFAULT FALSE,
    deleted_at TIMESTAMPTZ NULL,
    CONSTRAINT ck_documents_category CHECK (
        category IN (
            'contrato',
            'procuração',
            'petição',
            'parecer',
            'notificação',
            'certidão',
            'escritura',
            'acordo',
            'sentença',
            'recurso',
            'outro'
        )
    ),
    CONSTRAINT ck_documents_confidentiality CHECK (
        confidentiality IN ('público', 'interno', 'confidencial', 'restrito')
    ),
    CONSTRAINT ck_documents_status CHECK (
        status IN ('rascunho', 'em_revisão', 'aprovado', 'arquivado', 'expirado')
    )
);

CREATE INDEX IF NOT EXISTS ix_documents_company_active
    ON documents (company_id, is_deleted, creation_timestamp DESC);
CREATE INDEX IF NOT EXISTS ix_documents_client
    ON documents (company_id, client_id)
    WHERE client_id IS NOT NULL AND is_deleted = FALSE;
CREATE INDEX IF NOT EXISTS ix_documents_case
    ON documents (company_id, case_id)
    WHERE case_id IS NOT NULL AND is_deleted = FALSE;
CREATE INDEX IF NOT EXISTS ix_documents_storage_entry
    ON documents (storage_entry_id)
    WHERE storage_entry_id IS NOT NULL;
CREATE INDEX IF NOT EXISTS ix_documents_portal
    ON documents (company_id, client_id, visible_in_portal)
    WHERE visible_in_portal = TRUE AND is_deleted = FALSE;

-- Deferred FK from 0001 legal_deadlines.protocol_document_id -> documents(id)
DO $$
BEGIN
    IF NOT EXISTS (
        SELECT 1
        FROM pg_constraint
        WHERE conname = 'fk_legal_deadlines_protocol_document'
          AND conrelid = 'public.legal_deadlines'::regclass
    ) THEN
        ALTER TABLE legal_deadlines
            ADD CONSTRAINT fk_legal_deadlines_protocol_document
            FOREIGN KEY (protocol_document_id) REFERENCES documents (id) ON DELETE SET NULL;
    END IF;
END
$$;

-- 3. Contract Documents / CLM (ContractDocument.jsonc)
-- JSON columns: clauses_json (optional JSON array/object for structured clauses)
CREATE TABLE IF NOT EXISTS contract_documents (
    id BIGSERIAL PRIMARY KEY,
    creation_timestamp TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    company_id BIGINT NOT NULL REFERENCES companies (id) ON DELETE CASCADE,
    template_id BIGINT NULL REFERENCES document_templates (id) ON DELETE SET NULL,
    client_id BIGINT NOT NULL REFERENCES clients (id) ON DELETE RESTRICT,
    case_id BIGINT NULL REFERENCES legal_cases (id) ON DELETE SET NULL,
    title TEXT NOT NULL,
    doc_type TEXT NOT NULL DEFAULT 'outro',
    rendered_content TEXT NULL,
    clauses_json TEXT NULL,
    version_number INTEGER NOT NULL DEFAULT 1,
    lifecycle_status TEXT NOT NULL DEFAULT 'rascunho',
    confidentiality_level TEXT NOT NULL DEFAULT 'interno',
    signature_method TEXT NOT NULL DEFAULT 'govbr_gratuito',
    external_signature_url TEXT NULL,
    start_date DATE NULL,
    expiration_date DATE NULL,
    auto_renew BOOLEAN NOT NULL DEFAULT FALSE,
    readjustment_index TEXT NOT NULL DEFAULT 'nenhum',
    final_vault_document_id BIGINT NULL REFERENCES documents (id) ON DELETE SET NULL,
    responsible_user_id BIGINT NULL REFERENCES users (id) ON DELETE SET NULL,
    visible_in_portal BOOLEAN NOT NULL DEFAULT FALSE,
    updated_at TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    is_deleted BOOLEAN NOT NULL DEFAULT FALSE,
    deleted_at TIMESTAMPTZ NULL,
    CONSTRAINT ck_contract_documents_doc_type CHECK (
        doc_type IN ('procuracao', 'contrato_honorarios', 'contrato_cliente', 'minuta_processual', 'notificacao', 'outro')
    ),
    CONSTRAINT ck_contract_documents_lifecycle_status CHECK (
        lifecycle_status IN ('rascunho', 'em_revisao', 'aguardando_assinatura', 'assinado_vigente', 'encerrado')
    ),
    CONSTRAINT ck_contract_documents_confidentiality_level CHECK (
        confidentiality_level IN ('público', 'interno', 'confidencial', 'restrito')
    ),
    CONSTRAINT ck_contract_documents_signature_method CHECK (
        signature_method IN ('govbr_gratuito', 'icp_brasil', 'link_externo', 'fisica')
    ),
    CONSTRAINT ck_contract_documents_readjustment_index CHECK (
        readjustment_index IN ('IPCA', 'IGPM', 'SELIC', 'nenhum')
    )
);

CREATE INDEX IF NOT EXISTS ix_contract_documents_company_status
    ON contract_documents (company_id, is_deleted, lifecycle_status);
CREATE INDEX IF NOT EXISTS ix_contract_documents_client
    ON contract_documents (company_id, client_id)
    WHERE is_deleted = FALSE;
CREATE INDEX IF NOT EXISTS ix_contract_documents_case
    ON contract_documents (company_id, case_id)
    WHERE case_id IS NOT NULL AND is_deleted = FALSE;
CREATE INDEX IF NOT EXISTS ix_contract_documents_expiration
    ON contract_documents (company_id, expiration_date)
    WHERE expiration_date IS NOT NULL AND is_deleted = FALSE;

-- 4. Document Comments (DocumentComment.jsonc)
CREATE TABLE IF NOT EXISTS document_comments (
    id BIGSERIAL PRIMARY KEY,
    creation_timestamp TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    company_id BIGINT NOT NULL REFERENCES companies (id) ON DELETE CASCADE,
    document_id BIGINT NOT NULL REFERENCES documents (id) ON DELETE CASCADE,
    text TEXT NOT NULL,
    user_id BIGINT NOT NULL REFERENCES users (id) ON DELETE CASCADE
);

CREATE INDEX IF NOT EXISTS ix_document_comments_document_created
    ON document_comments (company_id, document_id, creation_timestamp DESC);

-- 5. Document Requests (DocumentRequest.jsonc)
CREATE TABLE IF NOT EXISTS document_requests (
    id BIGSERIAL PRIMARY KEY,
    creation_timestamp TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    company_id BIGINT NOT NULL REFERENCES companies (id) ON DELETE CASCADE,
    client_id BIGINT NOT NULL REFERENCES clients (id) ON DELETE CASCADE,
    case_id BIGINT NULL REFERENCES legal_cases (id) ON DELETE SET NULL,
    title TEXT NOT NULL,
    instructions TEXT NULL,
    due_date DATE NULL,
    status TEXT NOT NULL DEFAULT 'pendente',
    uploaded_document_id BIGINT NULL REFERENCES documents (id) ON DELETE SET NULL,
    uploaded_file_name TEXT NULL,
    review_notes TEXT NULL,
    created_by_user_id BIGINT NULL REFERENCES users (id) ON DELETE SET NULL,
    CONSTRAINT ck_document_requests_status CHECK (
        status IN ('pendente', 'enviado_cliente', 'aprovado', 'recusado')
    )
);

CREATE INDEX IF NOT EXISTS ix_document_requests_company_client_status
    ON document_requests (company_id, client_id, status);
CREATE INDEX IF NOT EXISTS ix_document_requests_case
    ON document_requests (company_id, case_id)
    WHERE case_id IS NOT NULL;
