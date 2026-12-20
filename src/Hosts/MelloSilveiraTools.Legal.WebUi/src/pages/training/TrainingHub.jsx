import React, { useState } from 'react';
import { apiClient } from '@/api/entityClient';
import { useQuery } from '@tanstack/react-query';
import { useNavigate, Navigate } from 'react-router-dom';
import { useAccessControl } from '@/hooks/useAccessControl';
import { Card, CardContent } from '@/components/ui/card';
import { Button } from '@/components/ui/button';
import { Badge } from '@/components/ui/badge';
import { Input } from '@/components/ui/input';
import { Skeleton } from '@/components/ui/skeleton';
import { BookOpen, Trophy, Target, Flame, Star, Search, ChevronRight, Plus, TrendingUp, Clock, Zap, Route, RotateCcw } from 'lucide-react';
import UserProgressCard from '@/components/training/UserProgressCard';
import SuggestedTrailCard from '@/components/training/SuggestedTrailCard';
import SmartQuestionSearch from '@/components/training/SmartQuestionSearch';
import GlobalRankingCard from '@/components/training/GlobalRankingCard';
import ShowDoMilhaoCard from '@/components/training/ShowDoMilhaoCard';
import { formatPrize } from '@/components/training/PrizeLadder';

const typeLabels = {
  concurso: 'Concurso', oab: 'OAB', enem: 'ENEM',
  vestibular: 'Vestibular', simulado: 'Simulado', outro: 'Outro',
};


export default function TrainingHub() {
  const navigate = useNavigate();
  const { canManageStudyContent, canAccessStudy, isLoading: loadingAccess, currentUser } = useAccessControl();
  const [search, setSearch] = useState('');
  const [selectedType, setSelectedType] = useState('all');

  const { data: exams = [], isLoading } = useQuery({
    queryKey: ['exams'],
    queryFn: () => apiClient.entities.ExamContest.filter({ is_active: true }, '-created_date', 100),
  });

  const { data: allProgress = [] } = useQuery({
    queryKey: ['my-progress', currentUser?.id],
    queryFn: () => apiClient.entities.UserProgress.filter({ user_id: currentUser.id }, '-session_date', 200),
    enabled: !!currentUser?.id,
  });

  const { data: questionCounts = [] } = useQuery({
    queryKey: ['question-counts'],
    queryFn: () => apiClient.entities.Question.filter({ is_active: true }, '-created_date', 500),
  });

  if (loadingAccess) return null;
  if (!canAccessStudy) return <Navigate to="/" replace />;

  const getQuestionsForExam = (examId) => questionCounts.filter(q => q.exam_contest_id === examId).length;

  const filtered = exams.filter(e => {
    const matchSearch = !search || e.name.toLowerCase().includes(search.toLowerCase()) ||
      e.banca?.toLowerCase().includes(search.toLowerCase()) ||
      e.subject_area?.toLowerCase().includes(search.toLowerCase());
    const matchType = selectedType === 'all' || e.type === selectedType;
    return matchSearch && matchType;
  });

  const types = ['all', ...new Set(exams.map(e => e.type))];

  // Global stats
  const totalXP = allProgress.reduce((s, p) => s + (p.xp_earned || 0), 0);
  const totalAnswered = allProgress.reduce((s, p) => s + (p.questions_answered || 0), 0);
  const totalCorrect = allProgress.reduce((s, p) => s + (p.questions_correct || 0), 0);
  const accuracy = totalAnswered > 0 ? Math.round((totalCorrect / totalAnswered) * 100) : 0;
  const streak = allProgress.length;

  // Collect unique question IDs answered incorrectly across recent sessions
  const wrongQuestionIds = [...new Set(
    allProgress.flatMap(p => (p.answers_given || []).filter(a => a.is_correct === false).map(a => a.question_id))
  )];

  return (
    <div className="space-y-8 max-w-6xl">
      {/* Header */}
      <div className="flex items-start justify-between flex-wrap gap-4">
        <div>
          <h1 className="font-heading text-2xl font-bold flex items-center gap-2">
            <BookOpen className="h-6 w-6 text-primary" /> Estudos
          </h1>
          <p className="text-sm text-muted-foreground mt-1">Treine com provas, trilhas ou jogue o Show do Milhão</p>
        </div>
        <div className="flex gap-2 flex-wrap">
          <Button variant="outline" onClick={() => navigate('/training/trails')} className="gap-2">
            <Route className="h-4 w-4" /> Trilhas de Estudo
          </Button>
          <Button variant="outline" onClick={() => navigate('/training/leaderboard')} className="gap-2">
            <Trophy className="h-4 w-4" /> Ranking
          </Button>
          <Button variant="outline" onClick={() => navigate('/training/dashboard')} className="gap-2">
            <TrendingUp className="h-4 w-4" /> Meu Desempenho
          </Button>
          {canManageStudyContent && (
            <Button onClick={() => navigate('/training/admin')} className="gap-2">
              <Plus className="h-4 w-4" /> Gerenciar Conteúdo
            </Button>
          )}
        </div>
      </div>

      {/* Show do Milhão - Gamified Mode */}
      <ShowDoMilhaoCard />

      {/* Review wrong answers */}
      <div className="flex items-center justify-between rounded-xl border border-destructive/20 bg-destructive/5 p-4">
        <div className="flex items-center gap-3">
          <div className="h-10 w-10 rounded-lg bg-destructive/10 flex items-center justify-center">
            <RotateCcw className="h-5 w-5 text-destructive" />
          </div>
          <div>
            <p className="font-medium text-sm">Revisar erros</p>
            <p className="text-xs text-muted-foreground">
              {wrongQuestionIds.length > 0
                ? `${wrongQuestionIds.length} questão(ões) respondida(s) incorretamente nos últimos treinos`
                : 'Nenhum erro registrado ainda. Continue treinando!'}
            </p>
          </div>
        </div>
        <Button
          variant="default"
          className="gap-2"
          disabled={wrongQuestionIds.length === 0}
          onClick={() => navigate(`/training/session?qids=${wrongQuestionIds.slice(0, 20).join(',')}`)}
        >
          <RotateCcw className="h-4 w-4" /> Revisar agora
        </Button>
      </div>

      {/* Smart Question Search */}
      <SmartQuestionSearch />

      {/* Suggested Trail */}
      <SuggestedTrailCard />

      {/* User XP Stats */}
      {currentUser && (
        <div className="grid grid-cols-2 md:grid-cols-4 gap-3">
          {[
            { label: 'Prêmio Total', value: formatPrize(totalXP * 1000), icon: Trophy, color: 'text-amber-500', bg: 'bg-amber-50' },
            { label: 'Questões', value: totalAnswered, icon: Target, color: 'text-blue-600', bg: 'bg-blue-50' },
            { label: 'Acerto', value: `${accuracy}%`, icon: TrendingUp, color: 'text-green-600', bg: 'bg-green-50' },
            { label: 'Sessões', value: streak, icon: Flame, color: 'text-orange-500', bg: 'bg-orange-50' },
          ].map(({ label, value, icon: Icon, color, bg }) => (
            <div key={label} className={`rounded-xl p-4 ${bg} border border-border/40`}>
              <Icon className={`h-5 w-5 ${color} mb-2`} />
              <p className="text-2xl font-bold font-heading">{value}</p>
              <p className="text-xs text-muted-foreground">{label}</p>
            </div>
          ))}
        </div>
      )}

      {/* Progress breakdown */}
      {allProgress.length > 0 && (
        <UserProgressCard progress={allProgress} />
      )}

      {/* Global Ranking */}
      <GlobalRankingCard />

      {/* Search & Filter */}
      <div className="flex flex-wrap gap-3 items-center">
        <div className="relative flex-1 min-w-52">
          <Search className="absolute left-3 top-1/2 -translate-y-1/2 h-4 w-4 text-muted-foreground" />
          <Input className="pl-9" placeholder="Buscar prova, banca ou área..." value={search} onChange={e => setSearch(e.target.value)} />
        </div>
        <div className="flex gap-2 flex-wrap">
          {types.map(t => (
            <button
              key={t}
              onClick={() => setSelectedType(t)}
              className={`px-3 py-1.5 rounded-full text-xs font-medium transition-colors ${
                selectedType === t ? 'bg-primary text-primary-foreground' : 'bg-muted text-muted-foreground hover:bg-muted/70'
              }`}
            >
              {t === 'all' ? 'Todos' : typeLabels[t] || t}
            </button>
          ))}
        </div>
      </div>

      {/* Exam Grid */}
      {isLoading ? (
        <div className="grid grid-cols-1 md:grid-cols-2 lg:grid-cols-3 gap-4">
          {[...Array(6)].map((_, i) => <Skeleton key={i} className="h-44 rounded-xl" />)}
        </div>
      ) : filtered.length === 0 ? (
        <div className="py-20 text-center bg-card rounded-xl border">
          <BookOpen className="h-12 w-12 text-muted-foreground/20 mx-auto mb-3" />
          <p className="text-muted-foreground font-medium">Nenhuma prova disponível</p>
          {canManageStudyContent && (
            <Button variant="outline" className="mt-4" onClick={() => navigate('/training/admin')}>
              <Plus className="h-4 w-4 mr-2" /> Adicionar prova
            </Button>
          )}
        </div>
      ) : (
        <div className="grid grid-cols-1 md:grid-cols-2 lg:grid-cols-3 gap-4">
          {filtered.map(exam => {
            const qCount = getQuestionsForExam(exam.id);
            const myProgress = allProgress.filter(p => p.exam_contest_id === exam.id);
            const myXP = myProgress.reduce((s, p) => s + (p.xp_earned || 0), 0);
            return (
              <Card
                key={exam.id}
                className="group cursor-pointer hover:shadow-lg hover:shadow-primary/5 transition-all duration-300 hover:-translate-y-0.5 border-border/60"
                onClick={() => navigate(`/training/session?exam=${exam.id}`)}
              >
                <CardContent className="p-5">
                  <div className="flex items-start justify-between mb-3">
                    <div className="flex-1">
                      <div className="flex items-center gap-2 mb-1 flex-wrap">
                        <span className="text-[10px] uppercase tracking-wider font-medium text-muted-foreground">
                          {typeLabels[exam.type] || exam.type}
                        </span>
                        {exam.year && <span className="text-[10px] text-muted-foreground">· {exam.year}</span>}
                      </div>
                      <h3 className="font-heading font-semibold text-base leading-tight">{exam.name}</h3>
                    </div>
                    {exam.type && (
                      <span className="text-[10px] px-2 py-0.5 rounded-full font-medium bg-muted text-muted-foreground">
                        {typeLabels[exam.type] || exam.type}
                      </span>
                    )}
                  </div>

                  {exam.subject_area && (
                    <p className="text-xs text-muted-foreground mb-3 line-clamp-1">{exam.subject_area}</p>
                  )}

                  <div className="flex items-center gap-3 text-xs text-muted-foreground mb-4 flex-wrap">
                    {exam.banca && <span className="bg-muted px-2 py-0.5 rounded font-medium">{exam.banca}</span>}
                    {exam.organization && <span className="truncate">{exam.organization}</span>}
                  </div>

                  <div className="flex items-center justify-between">
                    <div className="flex items-center gap-3">
                      <span className="flex items-center gap-1 text-xs text-muted-foreground">
                        <Target className="h-3 w-3" /> {qCount} questões
                      </span>
                      {myXP > 0 && (
                        <span className="flex items-center gap-1 text-xs text-amber-600 font-medium">
                          <Star className="h-3 w-3" /> {myXP} XP
                        </span>
                      )}
                    </div>
                    <ChevronRight className="h-4 w-4 text-muted-foreground group-hover:text-primary transition-colors" />
                  </div>
                </CardContent>
              </Card>
            );
          })}
        </div>
      )}
    </div>
  );
}
