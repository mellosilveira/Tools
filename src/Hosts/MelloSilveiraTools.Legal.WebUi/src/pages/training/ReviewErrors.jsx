import React, { useMemo } from 'react';
import { apiClient } from '@/api/entityClient';
import { useQuery } from '@tanstack/react-query';
import { useNavigate, Navigate } from 'react-router-dom';
import { useAccessControl } from '@/hooks/useAccessControl';
import BackHeader from '@/components/layout/BackHeader';
import { Button } from '@/components/ui/button';
import { Card, CardContent } from '@/components/ui/card';
import { Badge } from '@/components/ui/badge';
import { Skeleton } from '@/components/ui/skeleton';
import { RotateCcw, CheckCircle2, BookOpen } from 'lucide-react';

export default function ReviewErrors() {
  const navigate = useNavigate();
  const { currentUser, canAccessStudy, isLoading: loadingAccess } = useAccessControl();

  const { data: progress = [], isLoading: loadingProgress } = useQuery({
    queryKey: ['my-progress', currentUser?.id],
    queryFn: () => apiClient.entities.UserProgress.filter({ user_id: currentUser.id }, '-session_date', 200),
    enabled: !!currentUser?.id,
  });

  const wrongIds = useMemo(() => [...new Set(
    progress.flatMap(session => (session.answers_given || [])
      .filter(answer => answer.is_correct === false)
      .map(answer => answer.question_id))
  )].filter(Boolean), [progress]);

  const { data: questions = [], isLoading: loadingQuestions } = useQuery({
    queryKey: ['review-questions', wrongIds.join(',')],
    queryFn: () => apiClient.entities.Question.filter({ id: { $in: wrongIds.slice(0, 50) } }),
    enabled: wrongIds.length > 0,
  });

  if (loadingAccess) return null;
  if (!canAccessStudy) return <Navigate to="/" replace />;

  const isLoading = loadingProgress || (wrongIds.length > 0 && loadingQuestions);

  return (
    <div className="space-y-6 max-w-4xl">
      <BackHeader title="Revisar Erros" backPath="/training" />
      <div className="flex flex-col sm:flex-row sm:items-end justify-between gap-4">
        <div>
          <h1 className="font-heading text-2xl font-bold flex items-center gap-2">
            <RotateCcw className="h-6 w-6 text-destructive" /> Revisar Erros
          </h1>
          <p className="text-sm text-muted-foreground mt-1">
            Questões respondidas incorretamente nos seus treinos recentes
          </p>
        </div>
        {wrongIds.length > 0 && (
          <Button
            className="gap-2"
            onClick={() => navigate(`/training/session?qids=${wrongIds.slice(0, 20).join(',')}`)}
          >
            <RotateCcw className="h-4 w-4" /> Treinar estas questões
          </Button>
        )}
      </div>

      {isLoading ? (
        <div className="space-y-3">
          {[...Array(4)].map((_, i) => <Skeleton key={i} className="h-20 rounded-xl" />)}
        </div>
      ) : wrongIds.length === 0 ? (
        <div className="py-20 text-center bg-card rounded-xl border">
          <CheckCircle2 className="h-12 w-12 text-emerald-500/40 mx-auto mb-3" />
          <p className="font-medium text-muted-foreground">Nenhum erro registrado</p>
          <p className="text-xs text-muted-foreground/70 mt-1">Continue treinando — as questões erradas aparecem aqui.</p>
          <Button variant="outline" className="mt-4" onClick={() => navigate('/training')}>
            <BookOpen className="h-4 w-4 mr-2" /> Ir para o Hub de Treino
          </Button>
        </div>
      ) : (
        <div className="space-y-3">
          {questions.map(question => (
            <Card key={question.id}>
              <CardContent className="p-4 space-y-2">
                <div className="flex items-center gap-2 flex-wrap">
                  <Badge variant="outline" className="text-[10px]">{question.subject || 'Geral'}</Badge>
                  {question.topic && <span className="text-[11px] text-muted-foreground">{question.topic}</span>}
                  {question.difficulty && <Badge variant="secondary" className="text-[10px]">{question.difficulty}</Badge>}
                </div>
                <p className="text-sm text-foreground/90 line-clamp-3">{question.statement}</p>
              </CardContent>
            </Card>
          ))}
        </div>
      )}
    </div>
  );
}
