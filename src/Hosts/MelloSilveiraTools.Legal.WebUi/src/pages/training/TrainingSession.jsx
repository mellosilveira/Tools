import React, { useState, useEffect, useRef } from 'react';
import { apiClient } from '@/api/entityClient';
import { useQuery, useMutation, useQueryClient } from '@tanstack/react-query';
import { useNavigate, Navigate } from 'react-router-dom';
import { useAccessControl } from '@/hooks/useAccessControl';
import { Button } from '@/components/ui/button';
import { Badge } from '@/components/ui/badge';
import { Progress } from '@/components/ui/progress';
import { Skeleton } from '@/components/ui/skeleton';
import { cn } from '@/lib/utils';
import { ArrowLeft, Clock, CheckCircle, XCircle, BookOpen, AlertTriangle, ChevronRight, Route, Trophy, LogOut } from 'lucide-react';
import { toast } from 'sonner';
import AnswerFeedback from '@/components/training/AnswerFeedback';
import BackHeader from '@/components/layout/BackHeader';
import PrizeLadder, { generatePrizeLadder, formatPrize, getSafeHavenPrize, getPrizeForLevel } from '@/components/training/PrizeLadder';
import Lifelines from '@/components/training/Lifelines';
import SessionStartScreen from '@/components/training/SessionStartScreen';
import { saveTrainingSession, loadTrainingSession, clearTrainingSession } from '@/lib/trainingSessionStorage';
import { Dialog, DialogContent, DialogHeader, DialogTitle, DialogDescription, DialogFooter } from '@/components/ui/dialog';

export default function TrainingSession() {
  const navigate = useNavigate();
  const queryClient = useQueryClient();
  const urlParams = new URLSearchParams(window.location.search);
  const examId = urlParams.get('exam');
  const trailSubject = urlParams.get('subject');
  const trailTopic = urlParams.get('topic');
  const trailDifficulty = urlParams.get('difficulty');
  const trailQIds = urlParams.get('qids');
  const trailTitle = urlParams.get('trail');

  // Session init state
  const [sessionInitialized, setSessionInitialized] = useState(false);
  const [savedSessionData, setSavedSessionData] = useState(null);
  const [showRestoreDialog, setShowRestoreDialog] = useState(false);
  const [restoredQuestionIds, setRestoredQuestionIds] = useState(null);
  const [restoredExamId, setRestoredExamId] = useState(null);
  const [restoredExamName, setRestoredExamName] = useState('');
  const restoreStartedRef = useRef(false);

  // Start screen state
  const [gameStarted, setGameStarted] = useState(false);
  const [numQuestions, setNumQuestions] = useState(10);
  const [selectedSubjects, setSelectedSubjects] = useState([]);
  const [gameQuestions, setGameQuestions] = useState([]);

  // Game state
  const [currentIdx, setCurrentIdx] = useState(0);
  const [selected, setSelected] = useState(null);
  const [essayText, setEssayText] = useState('');
  const [submitted, setSubmitted] = useState(false);
  const [selfEvaluated, setSelfEvaluated] = useState(null);
  const [answers, setAnswers] = useState([]);
  const [sessionStart, setSessionStart] = useState(Date.now());
  const [questionStart, setQuestionStart] = useState(Date.now());
  const [elapsedSeconds, setElapsedSeconds] = useState(0);

  // Gamification state
  const [lifelines, setLifelines] = useState({ fifty: false, skip: false });
  const [eliminatedOptions, setEliminatedOptions] = useState([]);
  const [gameOver, setGameOver] = useState(false);
  const [walkedAway, setWalkedAway] = useState(false);
  const [showWalkAwayConfirm, setShowWalkAwayConfirm] = useState(false);
  const [showExitDialog, setShowExitDialog] = useState(false);
  const gameResultRef = useRef({ prizeWon: 0, outcome: 'completed', finalAnswers: [], numQuestions: 10 });

  const { data: currentUser } = useQuery({ queryKey: ['me'], queryFn: () => apiClient.auth.me() });
  const { canAccessStudy, isLoading: loadingAccess } = useAccessControl();

  const effectiveExamId = restoredExamId ?? examId;

  const { data: exam } = useQuery({
    queryKey: ['exam', effectiveExamId],
    queryFn: async () => {
      const list = await apiClient.entities.ExamContest.filter({ id: effectiveExamId });
      return list[0] || null;
    },
    enabled: !!effectiveExamId && sessionInitialized,
  });

  const { data: fetchedQuestions = [], isLoading } = useQuery({
    queryKey: ['session-questions', restoredQuestionIds ? 'restored' : 'fresh', restoredQuestionIds ? restoredQuestionIds.join(',') : `${examId}-${trailSubject}-${trailTopic}-${trailDifficulty}-${trailQIds}`],
    queryFn: async () => {
      if (restoredQuestionIds) {
        return Promise.all(restoredQuestionIds.map(id => apiClient.entities.Question.filter({ id, is_active: true }))).then(r => r.flat());
      }
      let qs;
      if (trailQIds) {
        const ids = trailQIds.split(',').filter(Boolean);
        qs = await Promise.all(ids.map(id => apiClient.entities.Question.filter({ id, is_active: true }))).then(r => r.flat());
      } else if (trailSubject || trailDifficulty || trailTopic) {
        qs = await apiClient.entities.Question.filter({ is_active: true }, '-created_date', 500);
        qs = qs.filter(q => {
          if (trailSubject && q.subject !== trailSubject) return false;
          if (trailTopic && q.topic !== trailTopic) return false;
          if (trailDifficulty && q.difficulty !== trailDifficulty) return false;
          if (examId && q.exam_contest_id !== examId) return false;
          return true;
        });
      } else if (examId) {
        qs = await apiClient.entities.Question.filter({ exam_contest_id: examId, is_active: true });
      } else {
        qs = await apiClient.entities.Question.filter({ is_active: true }, '-created_date', 500);
      }
      return qs;
    },
    enabled: sessionInitialized,
  });

  const { data: allOptions = [] } = useQuery({
    queryKey: ['options-for-session', gameQuestions.map(q => q.id).join(',')],
    queryFn: () => Promise.all(
      gameQuestions.filter(q => q.question_type === 'objetiva').map(q =>
        apiClient.entities.QuestionOption.filter({ question_id: q.id })
      )
    ).then(res => res.flat()),
    enabled: gameQuestions.length > 0,
  });

  const { data: allAnswerKeys = [] } = useQuery({
    queryKey: ['answer-keys-for-session', gameQuestions.map(q => q.id).join(',')],
    queryFn: () => Promise.all(
      gameQuestions.filter(q => q.question_type === 'discursiva').map(q =>
        apiClient.entities.QuestionAnswer.filter({ question_id: q.id })
      )
    ).then(res => res.flat()),
    enabled: gameQuestions.length > 0,
  });

  const saveProgressMutation = useMutation({
    mutationFn: (data) => apiClient.entities.UserProgress.create(data),
    onSuccess: (result) => {
      queryClient.invalidateQueries({ queryKey: ['my-progress'] });
      navigate('/training/results', {
        state: {
          progressId: result.id,
          answers: gameResultRef.current.finalAnswers,
          questions: gameQuestions,
          prizeWon: gameResultRef.current.prizeWon,
          outcome: gameResultRef.current.outcome,
          numQuestions: gameResultRef.current.numQuestions,
        },
      });
    },
  });

  // On mount: check for saved session
  useEffect(() => {
    const saved = loadTrainingSession();
    if (saved && saved.questionIds?.length > 0 && !saved.completed) {
      setSavedSessionData(saved);
      setShowRestoreDialog(true);
    } else {
      clearTrainingSession();
      setSessionInitialized(true);
    }
  }, []);

  // Auto-start restored session when questions load
  useEffect(() => {
    if (restoredQuestionIds && fetchedQuestions.length > 0 && !gameStarted) {
      setGameQuestions(fetchedQuestions);
      setCurrentIdx(prev => Math.min(prev, fetchedQuestions.length - 1));
      setNumQuestions(prev => Math.min(prev, fetchedQuestions.length));
      setGameStarted(true);
    }
  }, [restoredQuestionIds, fetchedQuestions, gameStarted]);

  // Timer
  useEffect(() => {
    if (!gameStarted) return;
    const t = setInterval(() => setElapsedSeconds(Math.floor((Date.now() - sessionStart) / 1000)), 1000);
    return () => clearInterval(t);
  }, [sessionStart, gameStarted]);

  // Cap numQuestions to available (filtered by selected subjects)
  useEffect(() => {
    if (!gameStarted && !restoredQuestionIds && fetchedQuestions.length > 0) {
      const filtered = selectedSubjects.length > 0
        ? fetchedQuestions.filter(q => selectedSubjects.includes(q.subject))
        : fetchedQuestions;
      const max = Math.min(50, filtered.length);
      setNumQuestions(prev => Math.min(prev, max));
    }
  }, [fetchedQuestions, gameStarted, restoredQuestionIds, selectedSubjects]);

  // Available subjects for Show do Milhão topic selection
  const availableSubjects = [...new Set(fetchedQuestions.map(q => q.subject).filter(Boolean))].sort();
  const questionsForGame = selectedSubjects.length > 0
    ? fetchedQuestions.filter(q => selectedSubjects.includes(q.subject))
    : fetchedQuestions;

  // Derived values
  const currentQuestion = gameQuestions[currentIdx];
  const options = allOptions.filter(o => o.question_id === currentQuestion?.id).sort((a, b) => a.letter.localeCompare(b.letter));
  const answerKey = allAnswerKeys.find(a => a.question_id === currentQuestion?.id);
  const progress = gameQuestions.length > 0 ? ((currentIdx) / gameQuestions.length) * 100 : 0;
  const prizeLadder = generatePrizeLadder(numQuestions);
  const currentPrizeValue = getPrizeForLevel(currentIdx + 1, numQuestions);
  const correctCount = answers.filter(a => a.is_correct === true).length;
  const walkAwayPrize = getPrizeForLevel(correctCount, numQuestions);
  const isLastQuestion = currentIdx === gameQuestions.length - 1;
  const isWinningLast = submitted && isLastQuestion && answers[answers.length - 1]?.is_correct === true;

  // Handlers
  const handleStartGame = () => {
    const available = questionsForGame.length;
    const count = Math.min(numQuestions, Math.min(50, available));
    const shuffled = [...questionsForGame].sort(() => Math.random() - 0.5).slice(0, count);
    setNumQuestions(count);
    setGameQuestions(shuffled);
    setGameStarted(true);
    setSessionStart(Date.now());
    setQuestionStart(Date.now());
  };

  const handleRestore = () => {
    restoreStartedRef.current = true;
    const data = savedSessionData;
    setShowRestoreDialog(false);
    setRestoredQuestionIds(data.questionIds);
    setRestoredExamId(data.examId || null);
    setRestoredExamName(data.examName || '');
    setNumQuestions(data.numQuestions || data.questionIds.length);
    setCurrentIdx(Math.min(data.currentIdx || 0, (data.questionIds || []).length - 1));
    setAnswers(data.answers || []);
    setLifelines(data.lifelines || { fifty: false, skip: false });
    setEliminatedOptions(data.eliminatedOptions || []);
    setSelected(data.selected ?? null);
    setEssayText(data.essayText || '');
    setSubmitted(data.submitted || false);
    setSelfEvaluated(data.selfEvaluated ?? null);
    setGameOver(data.gameOver || false);
    setWalkedAway(data.walkedAway || false);
    setSessionStart(Date.now() - (data.elapsedSeconds || 0) * 1000);
    setQuestionStart(Date.now() - (data.questionElapsedSeconds || 0) * 1000);
    setSessionInitialized(true);
  };

  const handleDiscardSaved = () => {
    setShowRestoreDialog(false);
    clearTrainingSession();
    setSavedSessionData(null);
    setSessionInitialized(true);
  };

  const handleSaveAndExit = () => {
    saveTrainingSession({
      questionIds: gameQuestions.map(q => q.id),
      currentIdx,
      answers,
      lifelines,
      eliminatedOptions,
      selected,
      essayText,
      submitted,
      selfEvaluated,
      gameOver,
      walkedAway,
      elapsedSeconds: Math.floor((Date.now() - sessionStart) / 1000),
      questionElapsedSeconds: Math.floor((Date.now() - questionStart) / 1000),
      examId: effectiveExamId,
      examName: exam?.name || restoredExamName || 'Treino Livre',
      numQuestions,
      url: window.location.pathname + window.location.search,
    });
    setShowExitDialog(false);
    navigate('/training');
  };

  const handleExitWithoutSaving = () => {
    clearTrainingSession();
    setShowExitDialog(false);
    navigate('/training');
  };

  const handleSubmitAnswer = () => {
    if (!submitted) {
      const timeTaken = Math.floor((Date.now() - questionStart) / 1000);
      let isCorrect;
      if (currentQuestion.question_type === 'objetiva') {
        const correct = options.find(o => o.is_correct);
        isCorrect = selected === correct?.letter;
      } else {
        isCorrect = null;
      }
      const newAnswer = {
        question_id: currentQuestion.id,
        answer: currentQuestion.question_type === 'objetiva' ? selected : essayText,
        is_correct: isCorrect,
        time_taken: timeTaken,
      };
      setAnswers(prev => [...prev, newAnswer]);
      setSubmitted(true);
      if (isCorrect === false) setGameOver(true);
    }
  };

  const handleSelfEvaluate = (isCorrect) => {
    setSelfEvaluated(isCorrect);
    setAnswers(prev => {
      const updated = [...prev];
      updated[updated.length - 1] = { ...updated[updated.length - 1], is_correct: isCorrect };
      return updated;
    });
    if (isCorrect === false) setGameOver(true);
  };

  const handleNext = () => {
    if (currentIdx < gameQuestions.length - 1) {
      setCurrentIdx(prev => prev + 1);
      setSelected(null);
      setEssayText('');
      setSubmitted(false);
      setSelfEvaluated(null);
      setEliminatedOptions([]);
      setQuestionStart(Date.now());
    } else {
      finishGame('won');
    }
  };

  const handleFifty = () => {
    if (lifelines.fifty || currentQuestion?.question_type !== 'objetiva' || submitted) return;
    const wrongOptions = options.filter(o => !o.is_correct);
    const toEliminate = wrongOptions.sort(() => Math.random() - 0.5).slice(0, 2).map(o => o.letter);
    setEliminatedOptions(toEliminate);
    setLifelines(prev => ({ ...prev, fifty: true }));
    toast.info('50:50 — Duas alternativas incorretas foram eliminadas');
  };

  const handleSkip = () => {
    if (lifelines.skip || submitted) return;
    const newAnswer = {
      question_id: currentQuestion.id,
      answer: 'PULADA',
      is_correct: null,
      time_taken: 0,
      skipped: true,
    };
    const updatedAnswers = [...answers, newAnswer];
    setAnswers(updatedAnswers);
    setLifelines(prev => ({ ...prev, skip: true }));
    setEliminatedOptions([]);

    if (currentIdx < gameQuestions.length - 1) {
      setCurrentIdx(prev => prev + 1);
      setSelected(null);
      setEssayText('');
      setSubmitted(false);
      setSelfEvaluated(null);
      setQuestionStart(Date.now());
    } else {
      finishGame('completed', updatedAnswers);
    }
  };

  const handleWalkAway = () => {
    if (submitted) return;
    setShowWalkAwayConfirm(true);
  };

  const confirmWalkAway = () => {
    setShowWalkAwayConfirm(false);
    setWalkedAway(true);
    setGameOver(true);
  };

  const finishGame = (outcome, finalAnswers = answers) => {
    clearTrainingSession();
    const cc = finalAnswers.filter(a => a.is_correct === true).length;
    let prizeWon = 0;

    if (outcome === 'won' && cc === gameQuestions.length) {
      prizeWon = getPrizeForLevel(gameQuestions.length, numQuestions);
    } else if (outcome === 'walked') {
      prizeWon = getPrizeForLevel(cc, numQuestions);
    } else if (outcome === 'lost') {
      prizeWon = getSafeHavenPrize(cc, numQuestions);
    } else {
      prizeWon = getPrizeForLevel(cc, numQuestions);
    }

    const xpEarned = Math.max(1, Math.round(prizeWon / 1000));
    gameResultRef.current = { prizeWon, outcome, finalAnswers, numQuestions };

    saveProgressMutation.mutate({
      user_id: currentUser.id,
      user_name: currentUser.full_name || currentUser.email || 'Usuário',
      company_id: currentUser.company_id || '',
      session_date: new Date().toISOString(),
      exam_contest_id: effectiveExamId || '',
      exam_name: exam?.name || restoredExamName || 'Treino Livre',
      questions_answered: finalAnswers.length,
      questions_correct: cc,
      xp_earned: xpEarned,
      time_spent_seconds: Math.floor((Date.now() - sessionStart) / 1000),
      subject: trailSubject || currentQuestion?.subject || '',
      question_ids: gameQuestions.map(q => q.id),
      answers_given: finalAnswers,
    });
  };

  const handleFinish = () => {
    if (walkedAway) return finishGame('walked');
    if (gameOver) return finishGame('lost');
    return finishGame('won');
  };

  const formatTime = (s) => `${String(Math.floor(s / 60)).padStart(2, '0')}:${String(s % 60).padStart(2, '0')}`;

  // ─── Render: Init loading ───────────────────────────────
  if (loadingAccess) return null;
  if (!canAccessStudy) return <Navigate to="/" replace />;

  if (!sessionInitialized) {
    return (
      <div className="max-w-2xl mx-auto space-y-4 pt-4">
        <BackHeader title="Show do Milhão" backPath="/training" />
        <Skeleton className="h-6 w-48" />
        <Skeleton className="h-48 rounded-xl" />
      </div>
    );
  }

  // ─── Render: Restoring (waiting for questions) ──────────
  if (restoredQuestionIds && !gameStarted) {
    if (isLoading || !fetchedQuestions.length) {
      return (
        <div className="max-w-2xl mx-auto space-y-4 pt-4">
          <BackHeader title="Show do Milhão" backPath="/training" />
          <Skeleton className="h-6 w-48" />
          <Skeleton className="h-48 rounded-xl" />
          <div className="space-y-2">{[...Array(4)].map((_, i) => <Skeleton key={i} className="h-12 rounded-lg" />)}</div>
        </div>
      );
    }
  }

  // ─── Render: Start screen (new session) ─────────────────
  if (!gameStarted && !restoredQuestionIds) {
    if (isLoading) {
      return (
        <div className="max-w-2xl mx-auto space-y-4 pt-4">
          <BackHeader title="Show do Milhão" backPath="/training" />
          <Skeleton className="h-6 w-48" />
          <Skeleton className="h-48 rounded-xl" />
        </div>
      );
    }
    return (
      <SessionStartScreen
        exam={exam}
        trailTitle={trailTitle}
        trailSubject={trailSubject}
        available={questionsForGame.length}
        numQuestions={numQuestions}
        setNumQuestions={setNumQuestions}
        onStart={handleStartGame}
        onBack={() => navigate('/training')}
        availableSubjects={availableSubjects}
        selectedSubjects={selectedSubjects}
        setSelectedSubjects={setSelectedSubjects}
      />
    );
  }

  // ─── Render: No questions ───────────────────────────────
  if (!gameQuestions.length) {
    return (
      <div className="max-w-2xl mx-auto pt-8 text-center">
        <BackHeader title="Show do Milhão" backPath="/training" />
        <AlertTriangle className="h-12 w-12 text-amber-400 mx-auto mb-3" />
        <h2 className="font-heading font-bold text-xl mb-2">Sem questões disponíveis</h2>
        <p className="text-muted-foreground mb-6">
          {trailSubject
            ? `Nenhuma questão encontrada para ${trailSubject}${trailDifficulty ? ` (${trailDifficulty})` : ''}.`
            : 'Esta prova ainda não possui questões cadastradas.'}
        </p>
        <Button variant="outline" onClick={() => navigate('/training/trails')}>
          <ArrowLeft className="h-4 w-4 mr-2" /> Voltar para trilhas
        </Button>
      </div>
    );
  }

  // ─── Render: Game ───────────────────────────────────────
  return (
    <div className="max-w-5xl mx-auto space-y-5">
      <BackHeader title="Show do Milhão" backPath="/training" />

      <div className="flex items-center justify-between">
        <button onClick={() => setShowExitDialog(true)} className="flex items-center gap-1.5 text-sm text-muted-foreground hover:text-foreground transition-colors">
          <ArrowLeft className="h-4 w-4" /> Sair
        </button>
        <div className="flex items-center gap-3 text-sm">
          <span className="flex items-center gap-1.5 text-muted-foreground">
            <Clock className="h-4 w-4" /> {formatTime(elapsedSeconds)}
          </span>
          <span className="font-bold text-amber-600 text-base">{formatPrize(currentPrizeValue)}</span>
        </div>
      </div>

      <Progress value={progress} className="h-1.5" />

      <div className="flex gap-6">
        <div className="flex-1 min-w-0 space-y-4">
          <div className="flex items-center gap-2 flex-wrap">
            {trailTitle && (
              <Badge className="bg-primary/10 text-primary border-primary/20 text-xs">
                <Route className="h-3 w-3 mr-1" /> {trailTitle}
              </Badge>
            )}
            {exam && (
              <>
                <BookOpen className="h-4 w-4 text-primary" />
                <span className="text-sm font-medium">{exam.name}</span>
              </>
            )}
            {trailSubject && !exam && (
              <>
                <BookOpen className="h-4 w-4 text-primary" />
                <span className="text-sm font-medium">{trailSubject}{trailDifficulty ? ` · ${trailDifficulty}` : ''}</span>
              </>
            )}
            {currentQuestion?.subject && <Badge variant="outline" className="text-xs">{currentQuestion.subject}</Badge>}
          </div>

          <div className="bg-card rounded-xl border p-6 shadow-sm">
            <div className="flex items-start gap-3 mb-5">
              <span className="flex-shrink-0 h-7 w-7 rounded-full bg-gradient-to-br from-amber-400 to-amber-600 text-white text-xs font-bold flex items-center justify-center">
                {currentIdx + 1}
              </span>
              <div className="flex-1">
                <div className="flex items-center gap-2 mb-2 flex-wrap">
                  <Badge variant="outline" className="text-[10px]">
                    {currentQuestion?.question_type === 'objetiva' ? 'Objetiva' : 'Discursiva'}
                  </Badge>
                  {currentQuestion?.difficulty && (
                    <Badge variant="outline" className="text-[10px]">{currentQuestion.difficulty}</Badge>
                  )}
                  {currentQuestion?.year && (
                    <span className="text-[11px] text-muted-foreground">{currentQuestion.banca} {currentQuestion.year}</span>
                  )}
                </div>
                <p className="text-sm leading-relaxed text-foreground">{currentQuestion?.statement}</p>
              </div>
            </div>

            {currentQuestion?.question_type === 'objetiva' && (
              <div className="space-y-2">
                {options.map(opt => {
                  const isSelected = selected === opt.letter;
                  const isCorrect = opt.is_correct;
                  const isEliminated = eliminatedOptions.includes(opt.letter);
                  let style = 'border-border hover:border-amber-400/40 hover:bg-muted/30';
                  if (isEliminated) {
                    style = 'border-border opacity-25';
                  } else if (submitted) {
                    if (isCorrect) style = 'border-green-500 bg-green-50 text-green-800';
                    else if (isSelected && !isCorrect) style = 'border-red-400 bg-red-50 text-red-700';
                    else style = 'border-border opacity-60';
                  } else if (isSelected) {
                    style = 'border-amber-500 bg-amber-50';
                  }
                  return (
                    <button
                      key={opt.letter}
                      disabled={submitted || isEliminated}
                      onClick={() => setSelected(opt.letter)}
                      className={cn(
                        'w-full text-left flex items-start gap-3 p-3.5 rounded-lg border-2 transition-all text-sm',
                        style
                      )}
                    >
                      <span className={cn(
                        'flex-shrink-0 h-6 w-6 rounded-full border-2 flex items-center justify-center text-xs font-bold',
                        submitted && isCorrect ? 'border-green-500 bg-green-500 text-white' :
                        submitted && isSelected && !isCorrect ? 'border-red-400 bg-red-400 text-white' :
                        isSelected ? 'border-amber-500 bg-amber-500 text-white' : 'border-muted-foreground/30'
                      )}>
                        {submitted && isCorrect ? <CheckCircle className="h-3.5 w-3.5" /> :
                         submitted && isSelected && !isCorrect ? <XCircle className="h-3.5 w-3.5" /> :
                         opt.letter}
                      </span>
                      <span>{opt.text}</span>
                    </button>
                  );
                })}
              </div>
            )}

            {currentQuestion?.question_type === 'discursiva' && (
              <div className="space-y-3">
                <textarea
                  disabled={submitted}
                  value={essayText}
                  onChange={e => setEssayText(e.target.value)}
                  placeholder="Digite sua resposta aqui..."
                  className="w-full min-h-32 p-3 text-sm rounded-lg border border-input bg-background resize-y focus:outline-none focus:ring-1 focus:ring-ring disabled:opacity-60"
                />
              </div>
            )}

            {submitted && (
              <AnswerFeedback
                question={currentQuestion}
                options={options}
                answerKey={answerKey}
                userAnswer={currentQuestion?.question_type === 'objetiva' ? selected : essayText}
                isCorrect={currentQuestion?.question_type === 'objetiva' ? answers[answers.length - 1]?.is_correct : selfEvaluated}
                prizeEarned={currentPrizeValue}
                onSelfEvaluate={handleSelfEvaluate}
              />
            )}

            {(gameOver || isWinningLast) && (
              <div className={cn(
                'mt-4 rounded-lg border-2 p-5 text-center space-y-2',
                walkedAway ? 'border-blue-300 bg-blue-50' :
                gameOver ? 'border-red-300 bg-red-50' :
                'border-amber-300 bg-gradient-to-br from-amber-50 to-amber-100'
              )}>
                {walkedAway ? (
                  <>
                    <LogOut className="h-8 w-8 text-blue-500 mx-auto" />
                    <h3 className="font-heading text-lg font-bold text-blue-800">Você Parou!</h3>
                  </>
                ) : gameOver ? (
                  <>
                    <XCircle className="h-8 w-8 text-red-500 mx-auto" />
                    <h3 className="font-heading text-lg font-bold text-red-700">Resposta Errada!</h3>
                  </>
                ) : (
                  <>
                    <Trophy className="h-8 w-8 text-amber-500 mx-auto" />
                    <h3 className="font-heading text-lg font-bold text-amber-700">{formatPrize(getPrizeForLevel(gameQuestions.length, numQuestions))}!</h3>
                  </>
                )}
                <p className="text-sm text-muted-foreground">Prêmio:</p>
                <p className="text-3xl font-bold font-heading text-amber-600">
                  {formatPrize(
                    walkedAway ? walkAwayPrize :
                    gameOver ? getSafeHavenPrize(correctCount, numQuestions) :
                    getPrizeForLevel(gameQuestions.length, numQuestions)
                  )}
                </p>
                <Button
                  className="mt-2 bg-gradient-to-r from-amber-500 to-amber-600 hover:from-amber-600 hover:to-amber-700"
                  onClick={handleFinish}
                  disabled={saveProgressMutation.isPending}
                >
                  {saveProgressMutation.isPending ? 'Salvando...' : 'Ver Resultado'}
                </Button>
              </div>
            )}
          </div>

          {!submitted && !gameOver && (
            <Lifelines
              lifelines={lifelines}
              onFifty={handleFifty}
              onSkip={handleSkip}
              onWalkAway={handleWalkAway}
              disabled={submitted || gameOver}
              isObjetiva={currentQuestion?.question_type === 'objetiva'}
              walkAwayPrize={walkAwayPrize}
            />
          )}

          {!gameOver && !isWinningLast && (
            <div className="flex items-center justify-end">
              {!submitted ? (
                <Button
                  onClick={handleSubmitAnswer}
                  disabled={currentQuestion?.question_type === 'objetiva' ? !selected : !essayText.trim()}
                  className="bg-gradient-to-r from-amber-500 to-amber-600 hover:from-amber-600 hover:to-amber-700"
                >
                  Confirmar
                </Button>
              ) : (
                <Button
                  onClick={handleNext}
                  disabled={
                    saveProgressMutation.isPending ||
                    (currentQuestion?.question_type === 'discursiva' && selfEvaluated === null)
                  }
                  className="bg-gradient-to-r from-amber-500 to-amber-600 hover:from-amber-600 hover:to-amber-700"
                >
                  {currentIdx < gameQuestions.length - 1
                    ? <><span>Avançar</span><ChevronRight className="h-4 w-4 ml-1" /></>
                    : 'Ver Resultado'
                  }
                </Button>
              )}
            </div>
          )}
        </div>

        <div className="hidden md:block w-56 flex-shrink-0">
          <div className="sticky top-4 bg-card rounded-xl border p-3 shadow-sm">
            <h3 className="text-xs font-semibold text-muted-foreground uppercase tracking-wider mb-2 text-center flex items-center justify-center gap-1">
              <Trophy className="h-3 w-3 text-amber-500" /> Premiação
            </h3>
            <PrizeLadder ladder={prizeLadder} currentLevel={currentIdx + 1} maxHeight="65vh" />
            {walkAwayPrize > 0 && !submitted && !gameOver && (
              <p className="text-[10px] text-center text-muted-foreground mt-2 pt-2 border-t">
                Parar: <span className="font-bold text-blue-600">{formatPrize(walkAwayPrize)}</span>
              </p>
            )}
          </div>
        </div>
      </div>

      {/* Walk Away Confirmation */}
      <Dialog open={showWalkAwayConfirm} onOpenChange={setShowWalkAwayConfirm}>
        <DialogContent>
          <DialogHeader>
            <DialogTitle>Parar e levar o prêmio?</DialogTitle>
            <DialogDescription>
              Você vai encerrar o jogo e levar {formatPrize(walkAwayPrize)}.
              {walkAwayPrize === 0 && ' Você não acertou nenhuma questão ainda, então não há prêmio para levar.'}
              {' '}Tem certeza?
            </DialogDescription>
          </DialogHeader>
          <DialogFooter>
            <Button variant="outline" onClick={() => setShowWalkAwayConfirm(false)}>
              Continuar jogando
            </Button>
            <Button variant="destructive" onClick={confirmWalkAway}>
              Parar e levar {formatPrize(walkAwayPrize)}
            </Button>
          </DialogFooter>
        </DialogContent>
      </Dialog>

      {/* Exit Confirmation */}
      <Dialog open={showExitDialog} onOpenChange={setShowExitDialog}>
        <DialogContent>
          <DialogHeader>
            <DialogTitle>Sair da sessão?</DialogTitle>
            <DialogDescription>
              Você pode salvar seu progresso para continuar depois ou sair sem salvar (perde todo o progresso desta sessão).
            </DialogDescription>
          </DialogHeader>
          <DialogFooter className="flex-col-reverse sm:flex-row sm:justify-end gap-2">
            <Button variant="outline" onClick={handleExitWithoutSaving}>
              Sair sem salvar
            </Button>
            <Button onClick={handleSaveAndExit}>
              Salvar e sair
            </Button>
          </DialogFooter>
        </DialogContent>
      </Dialog>

      {/* Restore Saved Session */}
      <Dialog open={showRestoreDialog} onOpenChange={(open) => {
        setShowRestoreDialog(open);
        if (!open && !restoreStartedRef.current) handleDiscardSaved();
      }}>
        <DialogContent>
          <DialogHeader>
            <DialogTitle>Continuar sessão salva?</DialogTitle>
            <DialogDescription>
              Você tem uma sessão em andamento{savedSessionData?.examName ? ` (${savedSessionData.examName})` : ''}.
              {' '}Deseja continuar de onde parou ou começar uma nova?
            </DialogDescription>
          </DialogHeader>
          <DialogFooter className="flex-col-reverse sm:flex-row sm:justify-end gap-2">
            <Button variant="outline" onClick={handleDiscardSaved}>
              Começar nova
            </Button>
            <Button onClick={handleRestore}>
              Continuar
            </Button>
          </DialogFooter>
        </DialogContent>
      </Dialog>
    </div>
  );
}
