import React, { useState } from 'react';
import { apiClient } from '@/api/entityClient';
import { useQuery } from '@tanstack/react-query';
import { useNavigate } from 'react-router-dom';
import { Card, CardContent } from '@/components/ui/card';
import { Button } from '@/components/ui/button';
import { Badge } from '@/components/ui/badge';
import { Skeleton } from '@/components/ui/skeleton';
import { Route, ChevronRight, Clock, Target, ArrowLeft, BookOpen, CheckCircle, Star, Layers, Wand2, Link2, Filter, Search } from 'lucide-react';
import { Input } from '@/components/ui/input';
import BackHeader from '@/components/layout/BackHeader';
import { Navigate } from 'react-router-dom';
import { useAccessControl } from '@/hooks/useAccessControl';

export default function StudyTrails() {
  const navigate = useNavigate();
  const [selectedTrail, setSelectedTrail] = useState(null);
  const [filterSubject, setFilterSubject] = useState('all');
  const [filterDifficulty, setFilterDifficulty] = useState('all');
  const [searchQuery, setSearchQuery] = useState('');

  const { data: trails = [], isLoading } = useQuery({
    queryKey: ['study-trails'],
    queryFn: () => apiClient.entities.StudyTrail.filter({ is_active: true }, '-created_date', 100),
  });

  const { data: myProgress = [] } = useQuery({
    queryKey: ['my-progress', currentUser?.id],
    queryFn: () => apiClient.entities.UserProgress.filter({ user_id: currentUser.id }, '-session_date', 500),
    enabled: !!currentUser?.id,
  });

  const { data: allQuestions = [] } = useQuery({
    queryKey: ['all-questions-trails'],
    queryFn: () => apiClient.entities.Question.filter({ is_active: true }, '-created_date', 500),
  });

  const { canAccessStudy, isLoading: loadingAccess, currentUser } = useAccessControl();

  if (loadingAccess) return null;
  if (!canAccessStudy) return <Navigate to="/" replace />;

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

  // Extract unique subjects and difficulties from all trail steps
  const allSubjects = [...new Set(
    trails.flatMap(t => (t.steps || []).map(s => s.subject).filter(Boolean))
  )].sort();
  const difficulties = ['fácil', 'médio', 'difícil'];

  // Filter trails by search query (title or linked subjects) + selected filters
  const filteredTrails = trails.filter(trail => {
    const searchLower = searchQuery.toLowerCase().trim();
    const matchSearch = !searchLower ||
      trail.title?.toLowerCase().includes(searchLower) ||
      trail.description?.toLowerCase().includes(searchLower) ||
      (trail.steps || []).some(s => s.subject?.toLowerCase().includes(searchLower) || s.topic?.toLowerCase().includes(searchLower));
    if (!matchSearch) return false;
    if (filterSubject === 'all' && filterDifficulty === 'all') return true;
    return (trail.steps || []).some(step => {
      const matchSubject = filterSubject === 'all' || step.subject === filterSubject;
      const matchDifficulty = filterDifficulty === 'all' || step.difficulty === filterDifficulty;
      return matchSubject && matchDifficulty;
    });
  });

  if (selectedTrail) {
    const trail = selectedTrail;
    const completedExams = new Set(
      myProgress.filter(p => p.exam_contest_id).map(p => p.exam_contest_id)
    );

    return (
      <div className="space-y-6 max-w-4xl">
        <button onClick={() => setSelectedTrail(null)} className="flex items-center gap-1 text-sm text-muted-foreground hover:text-foreground">
          <ArrowLeft className="h-4 w-4" /> Voltar para trilhas
        </button>

        <div>
          <h1 className="font-heading text-2xl font-bold flex items-center gap-2">
            <Route className="h-6 w-6 text-primary" /> {trail.title}
          </h1>
          {trail.target_audience && (
            <p className="text-sm text-muted-foreground mt-1">Público-alvo: {trail.target_audience}</p>
          )}
        </div>

        {trail.description && (
          <Card><CardContent className="p-4">
            <p className="text-sm text-muted-foreground">{trail.description}</p>
          </CardContent></Card>
        )}

        {/* Steps timeline */}
        <div className="space-y-3">
          {(trail.steps || []).map((step, idx) => {
            const isCompleted = completedExams.has(step.exam_contest_id);
            return (
              <Card key={idx} className={`transition-all ${isCompleted ? 'border-green-200 bg-green-50/40' : ''}`}>
                <CardContent className="p-5">
                  <div className="flex items-start gap-4">
                    <div className={`h-10 w-10 rounded-full flex items-center justify-center font-bold text-sm flex-shrink-0 ${
                      isCompleted ? 'bg-green-500 text-white' : 'bg-primary/10 text-primary'
                    }`}>
                      {isCompleted ? <CheckCircle className="h-5 w-5" /> : idx + 1}
                    </div>
                    <div className="flex-1 min-w-0">
                      <div className="flex items-center gap-2 mb-1 flex-wrap">
                        <h3 className="font-heading font-semibold text-base">{step.title || `Etapa ${idx + 1}`}</h3>
                        {isCompleted && <Badge className="bg-green-100 text-green-700 border-green-200 text-[10px]">Concluída</Badge>}
                      </div>
                      {step.description && (
                        <p className="text-sm text-muted-foreground mb-3">{step.description}</p>
                      )}
                      <div className="flex items-center gap-3 text-xs text-muted-foreground mb-3 flex-wrap">
                        {step.subject && (
                          <span className="flex items-center gap-1 bg-primary/10 text-primary px-2 py-0.5 rounded-full font-medium">
                            <Layers className="h-3 w-3" /> {step.subject}
                          </span>
                        )}
                        {step.topic && (
                          <span className="text-muted-foreground">{step.topic}</span>
                        )}
                        {step.difficulty && (
                          <Badge variant="outline" className="text-[10px]">{step.difficulty}</Badge>
                        )}
                        {step.exam_name && (
                          <span className="flex items-center gap-1">
                            <BookOpen className="h-3 w-3" /> {step.exam_name}
                          </span>
                        )}
                        <span className="flex items-center gap-1">
                          {step.auto_link !== false && <Link2 className="h-3 w-3 text-primary" />}
                          <Target className="h-3 w-3" /> {getStepQuestionCount(step)} questões
                        </span>
                        {step.estimated_time_minutes > 0 && (
                          <span className="flex items-center gap-1">
                            <Clock className="h-3 w-3" /> {step.estimated_time_minutes} min
                          </span>
                        )}
                      </div>
                      {(step.exam_contest_id || step.subject || getStepQuestionCount(step) > 0) && (
                        <Button
                          size="sm"
                          variant={isCompleted ? 'outline' : 'default'}
                          className="gap-2"
                          onClick={() => {
                            const params = new URLSearchParams();
                            if (step.exam_contest_id) params.set('exam', step.exam_contest_id);
                            if (step.subject) params.set('subject', step.subject);
                            if (step.topic) params.set('topic', step.topic);
                            if (step.difficulty) params.set('difficulty', step.difficulty);
                            if (step.auto_link === false && step.question_ids?.length) {
                              params.set('qids', step.question_ids.join(','));
                            }
                            params.set('trail', trail.title);
                            navigate(`/training/session?${params.toString()}`);
                          }}
                        >
                          {isCompleted ? 'Treinar Novamente' : 'Iniciar Etapa'}
                          <ChevronRight className="h-4 w-4" />
                        </Button>
                      )}
                    </div>
                  </div>
                </CardContent>
              </Card>
            );
          })}
        </div>
      </div>
    );
  }

  return (
    <div className="space-y-6 max-w-5xl">
      <BackHeader title="Trilhas" backPath="/training" />
      <div>
        <h1 className="font-heading text-2xl font-bold flex items-center gap-2">
          <Route className="h-6 w-6 text-primary" /> Trilhas de Estudo
        </h1>
        <p className="text-sm text-muted-foreground mt-1">Siga um caminho estruturado para se preparar com eficiência</p>
      </div>

      {/* Search bar */}
      {trails.length > 0 && (
        <div className="relative">
          <Search className="absolute left-3 top-1/2 -translate-y-1/2 h-4 w-4 text-muted-foreground" />
          <Input
            className="pl-9"
            placeholder="Buscar trilha por título ou disciplina..."
            value={searchQuery}
            onChange={e => setSearchQuery(e.target.value)}
          />
        </div>
      )}

      {/* Quick filters */}
      {trails.length > 0 && (
        <div className="space-y-3">
          <div className="flex items-center gap-2 text-sm font-medium text-muted-foreground">
            <Filter className="h-4 w-4" /> Filtrar por disciplina ou dificuldade
          </div>
          <div className="flex flex-wrap gap-2">
            <span className="text-xs text-muted-foreground self-center mr-1">Disciplina:</span>
            <button
              onClick={() => setFilterSubject('all')}
              className={`px-3 py-1.5 rounded-full text-xs font-medium transition-colors ${filterSubject === 'all' ? 'bg-primary text-primary-foreground' : 'bg-muted text-muted-foreground hover:bg-muted/70'}`}
            >
              Todas
            </button>
            {allSubjects.map(s => (
              <button
                key={s}
                onClick={() => setFilterSubject(s)}
                className={`px-3 py-1.5 rounded-full text-xs font-medium transition-colors ${filterSubject === s ? 'bg-primary text-primary-foreground' : 'bg-muted text-muted-foreground hover:bg-muted/70'}`}
              >
                {s}
              </button>
            ))}
          </div>
          <div className="flex flex-wrap gap-2">
            <span className="text-xs text-muted-foreground self-center mr-1">Dificuldade:</span>
            <button
              onClick={() => setFilterDifficulty('all')}
              className={`px-3 py-1.5 rounded-full text-xs font-medium transition-colors ${filterDifficulty === 'all' ? 'bg-primary text-primary-foreground' : 'bg-muted text-muted-foreground hover:bg-muted/70'}`}
            >
              Todas
            </button>
            {difficulties.map(d => (
              <button
                key={d}
                onClick={() => setFilterDifficulty(d)}
                className={`px-3 py-1.5 rounded-full text-xs font-medium transition-colors capitalize ${filterDifficulty === d ? 'bg-primary text-primary-foreground' : 'bg-muted text-muted-foreground hover:bg-muted/70'}`}
              >
                {d}
              </button>
            ))}
          </div>
        </div>
      )}

      {isLoading ? (
        <div className="grid grid-cols-1 md:grid-cols-2 gap-4">
          {[...Array(4)].map((_, i) => <Skeleton key={i} className="h-40 rounded-xl" />)}
        </div>
      ) : filteredTrails.length === 0 ? (
        <div className="py-20 text-center bg-card rounded-xl border">
          <Route className="h-12 w-12 text-muted-foreground/20 mx-auto mb-3" />
          <p className="text-muted-foreground font-medium">Nenhuma trilha disponível</p>
          <p className="text-xs text-muted-foreground mt-1">As trilhas são criadas pela equipe administrativa</p>
        </div>
      ) : (
        <div className="grid grid-cols-1 md:grid-cols-2 gap-4">
          {filteredTrails.map(trail => {
            const completedExams = new Set(
              myProgress.filter(p => p.exam_contest_id).map(p => p.exam_contest_id)
            );
            const totalSteps = trail.steps?.length || 0;
            const completedSteps = (trail.steps || []).filter(s => completedExams.has(s.exam_contest_id)).length;
            const progressPct = totalSteps > 0 ? Math.round((completedSteps / totalSteps) * 100) : 0;

            return (
              <Card
                key={trail.id}
                className="group cursor-pointer hover:shadow-lg hover:shadow-primary/5 transition-all duration-300 hover:-translate-y-0.5 border-border/60"
                onClick={() => setSelectedTrail(trail)}
              >
                <CardContent className="p-5">
                  <div className="flex items-start justify-between mb-3">
                    <div className="flex-1">
                      <div className="flex items-center gap-2 mb-1">
                        <Badge variant="outline" className="text-[10px]">{trail.steps?.length || 0} etapas</Badge>
                        {trail.is_suggested && (
                          <Badge className="text-[10px] bg-amber-100 text-amber-700 border-amber-200 gap-1">
                            <Star className="h-2.5 w-2.5" /> Sugerida
                          </Badge>
                        )}
                        {trail.auto_generated && (
                          <Badge variant="outline" className="text-[10px] gap-1">
                            <Wand2 className="h-2.5 w-2.5" /> Auto-gerada
                          </Badge>
                        )}
                      </div>
                      <h3 className="font-heading font-semibold text-base leading-tight">{trail.title}</h3>
                    </div>
                    <ChevronRight className="h-4 w-4 text-muted-foreground group-hover:text-primary transition-colors mt-1" />
                  </div>

                  {trail.description && (
                    <p className="text-xs text-muted-foreground mb-3 line-clamp-2">{trail.description}</p>
                  )}
                  {trail.target_audience && (
                    <p className="text-xs text-muted-foreground mb-3">👤 {trail.target_audience}</p>
                  )}

                  {totalSteps > 0 && (
                    <div>
                      <div className="flex items-center justify-between text-xs mb-1">
                        <span className="text-muted-foreground">{completedSteps}/{totalSteps} concluídas</span>
                        <span className="font-medium text-primary">{progressPct}%</span>
                      </div>
                      <div className="h-1.5 bg-muted rounded-full overflow-hidden">
                        <div className="h-full bg-primary rounded-full transition-all" style={{ width: `${progressPct}%` }} />
                      </div>
                    </div>
                  )}
                </CardContent>
              </Card>
            );
          })}
        </div>
      )}
    </div>
  );
}
