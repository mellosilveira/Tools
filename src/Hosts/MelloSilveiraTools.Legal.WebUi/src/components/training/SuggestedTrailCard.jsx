import React from 'react';
import { useNavigate } from 'react-router-dom';
import { useQuery } from '@tanstack/react-query';
import { apiClient } from '@/api/entityClient';
import { Card, CardContent } from '@/components/ui/card';
import { Button } from '@/components/ui/button';
import { Badge } from '@/components/ui/badge';
import { Skeleton } from '@/components/ui/skeleton';
import { Route, ChevronRight, Clock, Target, Star, Layers, ArrowRight } from 'lucide-react';

export default function SuggestedTrailCard() {
  const navigate = useNavigate();

  const { data: trails = [], isLoading } = useQuery({
    queryKey: ['suggested-trails'],
    queryFn: () => apiClient.entities.StudyTrail.filter({ is_active: true, is_suggested: true }, '-created_date', 10),
  });

  const { data: myProgress = [] } = useQuery({
    queryKey: ['my-progress-suggested'],
    queryFn: async () => {
      const me = await apiClient.auth.me();
      return apiClient.entities.UserProgress.filter({ user_id: me.id }, '-session_date', 500);
    },
  });

  const { data: allQuestions = [] } = useQuery({
    queryKey: ['all-questions-suggested'],
    queryFn: () => apiClient.entities.Question.filter({ is_active: true }, '-created_date', 500),
  });

  const getStepQuestionCount = (step) => {
    if (step.auto_link !== false) {
      return allQuestions.filter(q => {
        if (step.subject && q.subject !== step.subject) return false;
        if (step.topic && q.topic !== step.topic) return false;
        if (step.difficulty && q.difficulty !== step.difficulty) return false;
        if (step.exam_contest_id && q.exam_contest_id !== step.exam_contest_id) return false;
        return true;
      }).length;
    }
    return step.question_ids?.length || 0;
  };

  if (isLoading) {
    return <Skeleton className="h-32 rounded-xl" />;
  }

  if (trails.length === 0) return null;

  const trail = trails[0];
  const completedExams = new Set(myProgress.filter(p => p.exam_contest_id).map(p => p.exam_contest_id));
  const totalSteps = trail.steps?.length || 0;
  const completedSteps = (trail.steps || []).filter(s => completedExams.has(s.exam_contest_id)).length;
  const progressPct = totalSteps > 0 ? Math.round((completedSteps / totalSteps) * 100) : 0;
  const totalQuestions = (trail.steps || []).reduce((s, step) => s + getStepQuestionCount(step), 0);
  const totalTime = (trail.steps || []).reduce((s, step) => s + (step.estimated_time_minutes || 0), 0);
  const subjects = [...new Set((trail.steps || []).map(s => s.subject).filter(Boolean))];

  return (
    <Card className="relative overflow-hidden border-primary/20 bg-gradient-to-br from-primary/5 via-card to-accent/5">
      <div className="absolute top-0 right-0 w-40 h-40 bg-accent/10 rounded-full blur-3xl -translate-y-1/2 translate-x-1/3 pointer-events-none" />
      <CardContent className="p-6 relative">
        <div className="flex items-start justify-between gap-4 flex-wrap">
          <div className="flex-1 min-w-0">
            <div className="flex items-center gap-2 mb-2">
              <div className="flex items-center gap-1.5 bg-amber-100 text-amber-700 px-2.5 py-1 rounded-full text-[11px] font-semibold">
                <Star className="h-3 w-3 fill-amber-500 text-amber-500" /> Trilha Sugerida
              </div>
              <Badge variant="outline" className="text-[10px]">{totalSteps} etapas</Badge>
            </div>
            <h3 className="font-heading text-xl font-bold mb-1">{trail.title}</h3>
            {trail.description && (
              <p className="text-sm text-muted-foreground line-clamp-2 mb-3">{trail.description}</p>
            )}

            {/* Subject chips */}
            {subjects.length > 0 && (
              <div className="flex flex-wrap gap-1.5 mb-3">
                {subjects.slice(0, 5).map(s => (
                  <span key={s} className="inline-flex items-center gap-1 text-[11px] bg-primary/10 text-primary px-2 py-0.5 rounded-full font-medium">
                    <Layers className="h-2.5 w-2.5" /> {s}
                  </span>
                ))}
                {subjects.length > 5 && (
                  <span className="text-[11px] text-muted-foreground px-2 py-0.5">+{subjects.length - 5}</span>
                )}
              </div>
            )}

            <div className="flex items-center gap-4 text-xs text-muted-foreground mb-3">
              <span className="flex items-center gap-1"><Target className="h-3 w-3" /> {totalQuestions} questões</span>
              <span className="flex items-center gap-1"><Clock className="h-3 w-3" /> {totalTime} min</span>
              {trail.target_audience && <span className="truncate">👤 {trail.target_audience}</span>}
            </div>

            {totalSteps > 0 && (
              <div className="max-w-xs">
                <div className="flex items-center justify-between text-xs mb-1">
                  <span className="text-muted-foreground">{completedSteps}/{totalSteps} concluídas</span>
                  <span className="font-medium text-primary">{progressPct}%</span>
                </div>
                <div className="h-2 bg-muted rounded-full overflow-hidden">
                  <div className="h-full bg-primary rounded-full transition-all" style={{ width: `${progressPct}%` }} />
                </div>
              </div>
            )}
          </div>

          <div className="flex flex-col gap-2 flex-shrink-0">
            <Button onClick={() => navigate('/training/trails')} className="gap-2">
              {progressPct > 0 ? 'Continuar' : 'Iniciar Trilha'}
              <ArrowRight className="h-4 w-4" />
            </Button>
            <Button variant="ghost" size="sm" onClick={() => navigate('/training/trails')} className="gap-1 text-xs">
              Ver todas <ChevronRight className="h-3 w-3" />
            </Button>
          </div>
        </div>
      </CardContent>
    </Card>
  );
}
