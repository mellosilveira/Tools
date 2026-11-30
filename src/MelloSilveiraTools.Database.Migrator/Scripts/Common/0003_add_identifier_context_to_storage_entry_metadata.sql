-- ============================================================================
-- Migration: 0003_add_identifier_context_to_storage_entry_metadata.sql
-- Context: Common
-- Description: Aligns storage_entry_metadata with StorageEntryMetadata by adding
--              storage_entry_type, identifier, and context columns, indexing
--              (identifier, context), and removing the obsolete directory column.
-- Database Target: PostgreSQL ONLY (Current application design supports PostgreSQL exclusively).
-- ============================================================================

ALTER TABLE storage_entry_metadata
    ADD COLUMN IF NOT EXISTS storage_entry_type INT NOT NULL DEFAULT 0,
    ADD COLUMN IF NOT EXISTS identifier TEXT NOT NULL DEFAULT '',
    ADD COLUMN IF NOT EXISTS context TEXT NOT NULL DEFAULT '',
    DROP COLUMN IF EXISTS directory;

CREATE INDEX IF NOT EXISTS ix_storage_entry_metadata_identifier_context
    ON storage_entry_metadata (identifier, context);
