-- ============================================================================
-- Migration: 0004_create_legal_training.sql
-- Context: Legal
-- Description: Creates legal exam training and study tables (exam contests,
--              questions, objective options, discursive rubrics/selected answers,
--              study trails, and user progress sessions).
-- Database Target: PostgreSQL ONLY (Current application design supports PostgreSQL exclusively).
-- ============================================================================

-- 1. Exam Contests (ExamContest.jsonc; company_id NULL = shared content)
CREATE TABLE IF NOT EXISTS exam_contests (
    id BIGSERIAL PRIMARY KEY,
    creation_timestamp TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    company_id BIGINT NULL REFERENCES companies (id) ON DELETE CASCADE,
    name TEXT NOT NULL,
    type TEXT NOT NULL,
    organization TEXT NULL,
    banca TEXT NULL,
    year INTEGER NULL,
    description TEXT NULL,
    subject_area TEXT NULL,
    is_active BOOLEAN NOT NULL DEFAULT TRUE,
    CONSTRAINT ck_exam_contests_type CHECK (
        type IN ('concurso', 'oab', 'enem', 'vestibular', 'simulado', 'outro')
    )
);

CREATE INDEX IF NOT EXISTS ix_exam_contests_company_active
    ON exam_contests (company_id, is_active, type);
CREATE INDEX IF NOT EXISTS ix_exam_contests_global_active
    ON exam_contests (is_active, type)
    WHERE company_id IS NULL;

-- 2. Questions (Question.jsonc; company_id NULL = shared content)
CREATE TABLE IF NOT EXISTS questions (
    id BIGSERIAL PRIMARY KEY,
    creation_timestamp TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    company_id BIGINT NULL REFERENCES companies (id) ON DELETE CASCADE,
    exam_contest_id BIGINT NULL REFERENCES exam_contests (id) ON DELETE SET NULL,
    banca TEXT NULL,
    year INTEGER NULL,
    subject TEXT NOT NULL,
    topic TEXT NULL,
    question_type TEXT NOT NULL,
    statement TEXT NOT NULL,
    difficulty TEXT NOT NULL DEFAULT 'médio',
    explanation TEXT NULL,
    is_active BOOLEAN NOT NULL DEFAULT TRUE,
    CONSTRAINT ck_questions_type CHECK (question_type IN ('objetiva', 'discursiva')),
    CONSTRAINT ck_questions_difficulty CHECK (difficulty IN ('fácil', 'médio', 'difícil'))
);

CREATE INDEX IF NOT EXISTS ix_questions_company_subject
    ON questions (company_id, is_active, subject, difficulty);
CREATE INDEX IF NOT EXISTS ix_questions_exam_contest
    ON questions (exam_contest_id)
    WHERE exam_contest_id IS NOT NULL;

-- 3. Question Options (QuestionOption.jsonc; company_id NULL = shared content)
CREATE TABLE IF NOT EXISTS question_options (
    id BIGSERIAL PRIMARY KEY,
    creation_timestamp TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    company_id BIGINT NULL REFERENCES companies (id) ON DELETE CASCADE,
    question_id BIGINT NOT NULL REFERENCES questions (id) ON DELETE CASCADE,
    letter TEXT NOT NULL,
    text TEXT NOT NULL,
    is_correct BOOLEAN NOT NULL DEFAULT FALSE,
    CONSTRAINT uq_question_options_question_letter UNIQUE (question_id, letter),
    CONSTRAINT ck_question_options_letter CHECK (letter IN ('A', 'B', 'C', 'D', 'E'))
);

CREATE INDEX IF NOT EXISTS ix_question_options_question
    ON question_options (question_id);

-- 4. Question Answers (QuestionAnswer.jsonc + selected_option_id FK)
-- Supports both discursive answer rubrics (expected_answer, keywords_json, max_score)
-- and objective/discursive answer selections (selected_option_id, user_id).
-- JSON columns: keywords_json (JSON array of strings)
CREATE TABLE IF NOT EXISTS question_answers (
    id BIGSERIAL PRIMARY KEY,
    creation_timestamp TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    company_id BIGINT NULL REFERENCES companies (id) ON DELETE CASCADE,
    question_id BIGINT NOT NULL REFERENCES questions (id) ON DELETE CASCADE,
    selected_option_id BIGINT NULL REFERENCES question_options (id) ON DELETE SET NULL,
    user_id BIGINT NULL REFERENCES users (id) ON DELETE SET NULL,
    expected_answer TEXT NULL,
    keywords_json TEXT NULL,
    max_score NUMERIC(18,2) NOT NULL DEFAULT 10.00,
    notes TEXT NULL
);

CREATE INDEX IF NOT EXISTS ix_question_answers_question
    ON question_answers (question_id);
CREATE INDEX IF NOT EXISTS ix_question_answers_selected_option
    ON question_answers (selected_option_id)
    WHERE selected_option_id IS NOT NULL;
CREATE INDEX IF NOT EXISTS ix_question_answers_user
    ON question_answers (company_id, user_id)
    WHERE user_id IS NOT NULL;

-- 5. Study Trails (StudyTrail.jsonc; company_id NULL = shared content)
-- JSON columns: steps_json (JSON array of trail step objects)
CREATE TABLE IF NOT EXISTS study_trails (
    id BIGSERIAL PRIMARY KEY,
    creation_timestamp TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    company_id BIGINT NULL REFERENCES companies (id) ON DELETE CASCADE,
    title TEXT NOT NULL,
    description TEXT NULL,
    target_audience TEXT NULL,
    category TEXT NOT NULL DEFAULT 'outro',
    is_active BOOLEAN NOT NULL DEFAULT TRUE,
    is_suggested BOOLEAN NOT NULL DEFAULT FALSE,
    auto_generated BOOLEAN NOT NULL DEFAULT FALSE,
    steps_json TEXT NULL,
    CONSTRAINT ck_study_trails_category CHECK (
        category IN ('concurso', 'oab', 'enem', 'vestibular', 'simulado', 'outro')
    )
);

CREATE INDEX IF NOT EXISTS ix_study_trails_company_active
    ON study_trails (company_id, is_active, category);

-- 6. User Progress (UserProgress.jsonc)
-- JSON columns: question_ids_json (JSON array of question IDs),
--               answers_given_json (JSON array of {question_id, answer, is_correct})
CREATE TABLE IF NOT EXISTS user_progress (
    id BIGSERIAL PRIMARY KEY,
    creation_timestamp TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    company_id BIGINT NOT NULL REFERENCES companies (id) ON DELETE CASCADE,
    user_id BIGINT NOT NULL REFERENCES users (id) ON DELETE CASCADE,
    session_date TIMESTAMPTZ NOT NULL,
    exam_contest_id BIGINT NULL REFERENCES exam_contests (id) ON DELETE SET NULL,
    questions_answered INTEGER NOT NULL DEFAULT 0,
    questions_correct INTEGER NOT NULL DEFAULT 0,
    xp_earned INTEGER NOT NULL DEFAULT 0,
    time_spent_seconds INTEGER NOT NULL DEFAULT 0,
    subject TEXT NULL,
    question_ids_json TEXT NULL,
    answers_given_json TEXT NULL,
    CONSTRAINT ck_user_progress_counts_non_negative CHECK (
        questions_answered >= 0
        AND questions_correct >= 0
        AND xp_earned >= 0
        AND time_spent_seconds >= 0
    )
);

CREATE INDEX IF NOT EXISTS ix_user_progress_company_user_session
    ON user_progress (company_id, user_id, session_date DESC);
CREATE INDEX IF NOT EXISTS ix_user_progress_exam_contest
    ON user_progress (company_id, exam_contest_id)
    WHERE exam_contest_id IS NOT NULL;
