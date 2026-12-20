import React, { useEffect } from 'react';
import { useLocation, useNavigate } from 'react-router-dom';
import { useQuery } from '@tanstack/react-query';
import { apiClient } from '@/api/entityClient';
import { useAccessControl } from '@/hooks/useAccessControl';
import { Button } from '@/components/ui/button';
import { Badge } from '@/components/ui/badge';
import { CheckCircle, XCircle, Trophy, RotateCcw, Home, Star, Target, PartyPopper, LogOut } from 'lucide-react';
import BackHeader from '@/components/layout/BackHeader';
import PrizeLadder, { generatePrizeLadder, formatPrize } from '@/components/training/PrizeLadder';

export default function TrainingResults() {
  const { state } = useLocation();
  const navigate = useNavigate();
  const { currentUser } = useAccessControl();
  const { answers = [], questions = [], prizeWon = 0, outcome = 'completed', numQuestions = 10 } = state || {};

  const { data: allProgress = [] } = useQuery({
    queryKey: ['my-progress', currentUser?.id],
    queryFn: () => apiClient.entities.UserProgress.filter({ user_id: currentUser.id }, '-session_date', 200),
    enabled: !!currentUser?.id,
  });

  // Tópico 3: navigate in useEffect, not during render
  useEffect(() => {
    if (!state) {
      navigate('/training');
    }
  }, [state, navigate]);

  if (!state) return null;

  const correctAnswers = answers.filter(a => a.is_correct === true);
  const incorrectAnswers = answers.filter(a => a.is_correct === false);
  const discursiveAnswers = answers.filter(a => a.is_correct === null);
  const correctCount = correctAnswers.length;

  // Backward compat: if no prizeWon, estimate from old XP
  const xpFromAnswers = correctAnswers.reduce((sum, a) => sum + 10 + (a.time_taken < 30 ? 5 : 0), 0);
  const finalPrize = prizeWon > 0 ? prizeWon : xpFromAnswers * 1000;

  const totalXP = allProgress.reduce((s, p) => s + (p.xp_earned || 0), 0);
  const totalPrize = totalXP * 1000;
  const ladder = generatePrizeLadder(numQuestions);

  const getOutcomeDisplay = () => {
    if (outcome === 'won') return { icon: PartyPopper, label: 'VOCÊ GANHOU!', color: 'text-white' };
    if (outcome === 'walked') return { icon: LogOut, label: 'VOCÊ PAROU!', color: 'text-white' };
    return { icon: XCircle, label: 'FIM DE JOGO', color: 'text-white' };
  };

  const outcomeDisplay = getOutcomeDisplay();
  const OutcomeIcon = outcomeDisplay.icon;

  return (
    <div className="max-w-xl mx-auto py-6 space-y-6">
      <BackHeader title="Resultado" backPath="/training" />

      {/* Prize Hero */}
      <div className="bg-gradient-to-br from-amber-400 to-amber-600 rounded-2xl p-8 text-center shadow-lg shadow-amber-500/30">
        <OutcomeIcon className="h-12 w-12 text-white mx-auto mb-3" />
        <h2 className={`font-heading text-xl font-bold mb-2 ${outcomeDisplay.color}`}>
          {outcomeDisplay.label}
        </h2>
        <div className="text-5xl font-heading font-bold text-white my-3 drop-shadow-lg">
          {formatPrize(finalPrize)}
        </div>
        <p className="text-amber-100 text-sm">
          {correctCount} de {answers.length} questões corretas
        </p>
      </div>

      {/* Prize Ladder */}
      <div className="bg-card rounded-xl border p-4">
        <h3 className="text-xs font-semibold text-muted-foreground uppercase tracking-wider mb-3 text-center flex items-center justify-center gap-1">
          <Trophy className="h-3 w-3 text-amber-500" /> Escada de Prêmios
        </h3>
        <PrizeLadder ladder={ladder} currentLevel={0} wonLevel={correctCount} maxHeight="50vh" />
      </div>

      {/* Stats grid */}
      <div className="grid grid-cols-3 gap-3">
        <div className="bg-green-50 rounded-xl p-4 text-center border border-green-100">
          <CheckCircle className="h-5 w-5 text-green-600 mx-auto mb-1" />
          <p className="text-2xl font-bold text-green-700 font-heading">{correctAnswers.length}</p>
          <p className="text-xs text-green-600">Acertos</p>
        </div>
        <div className="bg-red-50 rounded-xl p-4 text-center border border-red-100">
          <XCircle className="h-5 w-5 text-red-500 mx-auto mb-1" />
          <p className="text-2xl font-bold text-red-600 font-heading">{incorrectAnswers.length}</p>
          <p className="text-xs text-red-500">Erros</p>
        </div>
        <div className="bg-blue-50 rounded-xl p-4 text-center border border-blue-100">
          <Target className="h-5 w-5 text-blue-600 mx-auto mb-1" />
          <p className="text-2xl font-bold text-blue-700 font-heading">{discursiveAnswers.length}</p>
          <p className="text-xs text-blue-600">Discursivas</p>
        </div>
      </div>

      {/* Total accumulated */}
      <div className="bg-gradient-to-r from-amber-50 to-amber-100 dark:from-amber-950/30 dark:to-amber-900/20 rounded-xl border border-amber-200 p-4 flex items-center justify-between">
        <div className="flex items-center gap-2">
          <Trophy className="h-5 w-5 text-amber-500" />
          <span className="text-sm font-medium">Prêmio Total Acumulado</span>
        </div>
        <span className="text-lg font-bold font-heading text-amber-600">{formatPrize(totalPrize)}</span>
      </div>

      {/* Per-question breakdown */}
      <div className="bg-card rounded-xl border overflow-hidden">
        <div className="p-4 border-b">
          <h3 className="font-heading font-semibold text-sm">Revisão das Questões</h3>
        </div>
        <div className="divide-y">
          {questions.map((q, idx) => {
            const ans = answers[idx];
            const isCorrect = ans?.is_correct;
            const prize = ladder.find(p => p.level === idx + 1)?.prize || 0;
            return (
              <div key={q.id} className="flex items-start gap-3 p-4">
                <div className={`flex-shrink-0 h-6 w-6 rounded-full flex items-center justify-center mt-0.5 ${
                  isCorrect === true ? 'bg-green-100' : isCorrect === false ? 'bg-red-100' : 'bg-blue-100'
                }`}>
                  {isCorrect === true ? <CheckCircle className="h-3.5 w-3.5 text-green-600" /> :
                   isCorrect === false ? <XCircle className="h-3.5 w-3.5 text-red-500" /> :
                   <Star className="h-3.5 w-3.5 text-blue-500" />}
                </div>
                <div className="flex-1 min-w-0">
                  <p className="text-xs font-medium text-foreground line-clamp-2">{q.statement}</p>
                  <div className="flex items-center gap-2 mt-1">
                    <Badge variant="outline" className="text-[10px]">
                      {q.question_type === 'objetiva' ? 'Objetiva' : 'Discursiva'}
                    </Badge>
                    {q.subject && <span className="text-[10px] text-muted-foreground">{q.subject}</span>}
                    {isCorrect === true && (
                      <span className="text-[10px] text-amber-600 font-medium">{formatPrize(prize)}</span>
                    )}
                  </div>
                </div>
                {ans?.answer && (
                  <span className="text-xs text-muted-foreground flex-shrink-0">
                    {q.question_type === 'objetiva' ? `Resp: ${ans.answer}` : '(Discursiva)'}
                  </span>
                )}
              </div>
            );
          })}
        </div>
      </div>

      {/* Actions */}
      <div className="flex gap-3">
        <Button variant="outline" className="flex-1" onClick={() => navigate('/training')}>
          <Home className="h-4 w-4 mr-2" /> Início
        </Button>
        <Button className="flex-1 bg-gradient-to-r from-amber-500 to-amber-600 hover:from-amber-600 hover:to-amber-700" onClick={() => window.history.back()}>
          <RotateCcw className="h-4 w-4 mr-2" /> Jogar Novamente
        </Button>
      </div>
    </div>
  );
}
