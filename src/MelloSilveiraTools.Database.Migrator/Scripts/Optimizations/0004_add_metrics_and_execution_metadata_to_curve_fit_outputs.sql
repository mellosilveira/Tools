-- ============================================================================
-- Migration: 0004_add_metrics_and_execution_metadata_to_curve_fit_outputs.sql
-- Context: Optimizations
-- Description: Adds goodness-of-fit metrics (r_squared, adjusted_r_squared,
--              root_mean_squared_error, aic, bic), sample/parameter counts
--              (sample_count, parameter_count), serialized parameter confidence
--              intervals (confidence_intervals), and renames legacy error column
--              to residual_sum_of_squares on mechanical_model_curve_fit_outputs.
-- Database Target: PostgreSQL ONLY (Current application design supports PostgreSQL exclusively).
-- ============================================================================

DO $$
BEGIN
    IF EXISTS (
        SELECT 1
        FROM information_schema.columns
        WHERE table_schema = 'public'
          AND table_name = 'mechanical_model_curve_fit_outputs'
          AND column_name = 'error'
    ) THEN
        ALTER TABLE mechanical_model_curve_fit_outputs RENAME COLUMN error TO residual_sum_of_squares;
    END IF;
END
$$;

ALTER TABLE mechanical_model_curve_fit_outputs
    ADD COLUMN IF NOT EXISTS r_squared DOUBLE PRECISION NOT NULL DEFAULT 0.0,
    ADD COLUMN IF NOT EXISTS adjusted_r_squared DOUBLE PRECISION NOT NULL DEFAULT 0.0,
    ADD COLUMN IF NOT EXISTS root_mean_squared_error DOUBLE PRECISION NOT NULL DEFAULT 0.0,
    ADD COLUMN IF NOT EXISTS aic DOUBLE PRECISION NOT NULL DEFAULT 0.0,
    ADD COLUMN IF NOT EXISTS bic DOUBLE PRECISION NOT NULL DEFAULT 0.0,
    ADD COLUMN IF NOT EXISTS sample_count INT NOT NULL DEFAULT 0,
    ADD COLUMN IF NOT EXISTS parameter_count INT NOT NULL DEFAULT 0,
    ADD COLUMN IF NOT EXISTS confidence_intervals TEXT NOT NULL DEFAULT '[]';
