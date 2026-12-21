import React, { useState } from 'react';
import { apiClient } from '@/api/entityClient';
import { useQuery, useMutation, useQueryClient } from '@tanstack/react-query';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { Label } from '@/components/ui/label';
import { Badge } from '@/components/ui/badge';
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from '@/components/ui/select';
import { Card, CardContent } from '@/components/ui/card';
import { Dialog, DialogContent, DialogHeader, DialogTitle } from '@/components/ui/dialog';
import { Skeleton } from '@/components/ui/skeleton';
import { Plus, Pencil, Trash2, ToggleLeft, ToggleRight, GripVertical, X, Route, Star, Wand2, Link2 } from 'lucide-react';
import AutoGenerateTrails from './AutoGenerateTrails';
import { toast } from 'sonner';
import { useAccessControl } from '@/hooks/useAccessControl';

const categoryOptions = [
  { value: 'concurso', label: 'Concurso' }, { value: 'oab', label: 'OAB' },
  { value: 'enem', label: 'ENEM' }, { value: 'vestibular', label: 'Vestibular' },
  { value: 'simulado', label: 'Simulado' }, { value: 'outro', label: 'Outro' },
];

const emptyForm = { title: '', description: '', target_audience: '', category: 'outro', is_active: true, is_suggested: false, steps: [] };

export default function StudyTrailManager() {
  const queryClient = useQueryClient();
  const { currentUser } = useAccessControl();
  const [open, setOpen] = useState(false);
  const [autoGenOpen, setAutoGenOpen] = useState(false);
  const [editing, setEditing] = useState(null);
  const [form, setForm] = useState(emptyForm);

  const { data: trails = [], isLoading } = useQuery({
    queryKey: ['all-trails-admin'],
    queryFn: () => apiClient.entities.StudyTrail.list('-created_date', 200),
  });

  const { data: exams = [] } = useQuery({
    queryKey: ['all-exams-admin'],
    queryFn: () => apiClient.entities.ExamContest.filter({ is_active: true }, '-created_date', 200),
  });

  const { data: allQuestions = [] } = useQuery({
    queryKey: ['all-questions-admin-trails'],
    queryFn: () => apiClient.entities.Question.filter({ is_active: true }, '-created_date', 500),
  });

  const uniqueSubjects = [...new Set(allQuestions.map(q => q.subject).filter(Boolean))].sort();

  const getDynamicQuestionCount = (step) => {
    return allQuestions.filter(q => {
      if (step.subject && q.subject !== step.subject) return false;
      if (step.topic && q.topic !== step.topic) return false;
      if (step.difficulty && q.difficulty !== step.difficulty) return false;
      if (step.exam_contest_id && q.exam_contest_id !== step.exam_contest_id) return false;
      return true;
    }).length;
  };

  const saveMutation = useMutation({
    mutationFn: (data) => editing
      ? apiClient.entities.StudyTrail.update(editing.id, data)
      : apiClient.entities.StudyTrail.create(data),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['all-trails-admin'] });
      queryClient.invalidateQueries({ queryKey: ['study-trails'] });
      toast.success(editing ? 'Trilha atualizada' : 'Trilha criada');
      setOpen(false);
      setEditing(null);
      setForm(emptyForm);
    },
  });

  const deleteMutation = useMutation({
    mutationFn: (id) => apiClient.entities.StudyTrail.delete(id),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['all-trails-admin'] });
      queryClient.invalidateQueries({ queryKey: ['study-trails'] });
      toast.success('Trilha removida');
    },
  });

  const toggleActiveMutation = useMutation({
    mutationFn: ({ id, is_active }) => apiClient.entities.StudyTrail.update(id, { is_active }),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: ['all-trails-admin'] }),
  });

  const openEdit = (trail) => {
    setEditing(trail);
    setForm({ ...emptyForm, ...trail });
    setOpen(true);
  };

  const openCreate = () => {
    setEditing(null);
    setForm(emptyForm);
    setOpen(true);
  };

  const handleSubmit = (e) => {
    e.preventDefault();
    if (!form.title) { toast.error('Informe o título da trilha'); return; }
    const steps = form.steps.map((s, i) => ({ ...s, step_number: i + 1 }));
    const payload = { ...form, steps };
    if (!editing) payload.company_id = currentUser?.company_id || '';
    saveMutation.mutate(payload);
  };

  const f = (k, v) => setForm(prev => ({ ...prev, [k]: v }));

  const addStep = () => {
    setForm(prev => ({
      ...prev,
      steps: [...prev.steps, { title: '', description: '', subject: '', topic: '', difficulty: '', exam_contest_id: '', exam_name: '', auto_link: true, question_ids: [], estimated_questions: 10, estimated_time_minutes: 30 }],
    }));
  };

  const updateStep = (idx, field, value) => {
    setForm(prev => ({
      ...prev,
      steps: prev.steps.map((s, i) => i === idx ? { ...s, [field]: value } : s),
    }));
  };

  const removeStep = (idx) => {
    setForm(prev => ({ ...prev, steps: prev.steps.filter((_, i) => i !== idx) }));
  };

  const moveStep = (idx, dir) => {
    setForm(prev => {
      const steps = [...prev.steps];
      const target = idx + dir;
      if (target < 0 || target >= steps.length) return prev;
      [steps[idx], steps[target]] = [steps[target], steps[idx]];
      return { ...prev, steps };
    });
  };

  return (
    <div className="space-y-4">
      <div className="flex justify-between items-center flex-wrap gap-2">
        <p className="text-sm text-muted-foreground">{trails.length} trilha{trails.length !== 1 ? 's' : ''} cadastrada{trails.length !== 1 ? 's' : ''}</p>
        <div className="flex gap-2">
          <Button onClick={() => setAutoGenOpen(true)} variant="outline" size="sm" className="gap-1.5">
            <Wand2 className="h-4 w-4" /> Gerar por Disciplina
          </Button>
          <Button onClick={openCreate} size="sm" className="gap-1.5"><Plus className="h-4 w-4" /> Nova Trilha</Button>
        </div>
      </div>

      <AutoGenerateTrails open={autoGenOpen} onOpenChange={setAutoGenOpen} />

      {isLoading ? (
        <div className="space-y-3">{[...Array(2)].map((_, i) => <Skeleton key={i} className="h-20 rounded-xl" />)}</div>
      ) : trails.length === 0 ? (
        <div className="py-16 text-center bg-card rounded-xl border">
          <Route className="h-10 w-10 text-muted-foreground/20 mx-auto mb-2" />
          <p className="text-muted-foreground text-sm">Nenhuma trilha cadastrada</p>
        </div>
      ) : (
        <div className="space-y-2">
          {trails.map(trail => (
            <Card key={trail.id} className={`transition-opacity ${!trail.is_active ? 'opacity-50' : ''}`}>
              <CardContent className="flex items-center gap-4 p-4">
                <div className="flex-1 min-w-0">
                  <div className="flex items-center gap-2 flex-wrap">
                    <h4 className="font-semibold text-sm">{trail.title}</h4>
                    <Badge variant="outline" className="text-[10px]">{trail.steps?.length || 0} etapas</Badge>
                    {!trail.is_active && <span className="text-[10px] px-2 py-0.5 bg-muted rounded-full text-muted-foreground">Inativo</span>}
                  </div>
                  {trail.target_audience && <p className="text-xs text-muted-foreground mt-0.5">{trail.target_audience}</p>}
                </div>
                <div className="flex items-center gap-1.5 flex-shrink-0">
                  <button onClick={() => toggleActiveMutation.mutate({ id: trail.id, is_active: !trail.is_active })} className="p-1.5 rounded hover:bg-muted text-muted-foreground hover:text-foreground transition-colors">
                    {trail.is_active ? <ToggleRight className="h-4 w-4 text-green-600" /> : <ToggleLeft className="h-4 w-4" />}
                  </button>
                  <Button variant="ghost" size="icon" className="h-8 w-8" onClick={() => openEdit(trail)}><Pencil className="h-3.5 w-3.5" /></Button>
                  <Button variant="ghost" size="icon" className="h-8 w-8 text-destructive hover:text-destructive" onClick={() => { if (confirm('Excluir esta trilha?')) deleteMutation.mutate(trail.id); }}><Trash2 className="h-3.5 w-3.5" /></Button>
                </div>
              </CardContent>
            </Card>
          ))}
        </div>
      )}

      <Dialog open={open} onOpenChange={setOpen}>
        <DialogContent className="max-w-2xl max-h-[90vh] overflow-y-auto">
          <DialogHeader>
            <DialogTitle className="font-heading">{editing ? 'Editar Trilha' : 'Nova Trilha'}</DialogTitle>
          </DialogHeader>
          <form onSubmit={handleSubmit} className="space-y-4 mt-2">
            <div className="space-y-1.5">
              <Label>Título *</Label>
              <Input value={form.title} onChange={e => f('title', e.target.value)} placeholder="Ex: Trilha para Concurso de Analista Judiciário" />
            </div>
            <div className="grid grid-cols-2 gap-3">
              <div className="space-y-1.5">
                <Label>Categoria</Label>
                <Select value={form.category} onValueChange={v => f('category', v)}>
                  <SelectTrigger><SelectValue /></SelectTrigger>
                  <SelectContent>{categoryOptions.map(o => <SelectItem key={o.value} value={o.value}>{o.label}</SelectItem>)}</SelectContent>
                </Select>
              </div>
              <div className="space-y-1.5">
                <Label>Público-alvo</Label>
                <Input value={form.target_audience} onChange={e => f('target_audience', e.target.value)} placeholder="Ex: Iniciantes em Direito" />
              </div>
            </div>
            <div className="space-y-1.5">
              <Label>Descrição</Label>
              <textarea value={form.description} onChange={e => f('description', e.target.value)} placeholder="Descreva a trilha..." className="w-full min-h-16 p-2.5 text-sm rounded-lg border border-input bg-background resize-y focus:outline-none focus:ring-1 focus:ring-ring" />
            </div>

            <label className="flex items-center gap-3 cursor-pointer p-3 rounded-lg border border-input bg-muted/30 hover:bg-muted/50 transition-colors">
              <input type="checkbox" checked={!!form.is_suggested} onChange={e => f('is_suggested', e.target.checked)} className="h-4 w-4 rounded accent-primary" />
              <div className="flex items-center gap-2">
                <Star className="h-4 w-4 text-amber-500" />
                <div>
                  <p className="text-sm font-medium">Trilha sugerida</p>
                  <p className="text-xs text-muted-foreground">Exibir no dashboard de treino como recomendação</p>
                </div>
              </div>
            </label>

            {/* Steps */}
            <div className="space-y-2">
              <div className="flex items-center justify-between">
                <Label>Etapas da Trilha</Label>
                <Button type="button" variant="outline" size="sm" onClick={addStep} className="gap-1">
                  <Plus className="h-3.5 w-3.5" /> Adicionar Etapa
                </Button>
              </div>
              {form.steps.length === 0 && (
                <p className="text-xs text-muted-foreground italic py-4 text-center">Adicione etapas para estruturar a trilha de estudo</p>
              )}
              {form.steps.map((step, idx) => (
                <Card key={idx} className="border-border/60">
                  <CardContent className="p-3 space-y-2">
                    <div className="flex items-center gap-2">
                      <div className="flex flex-col">
                        <button type="button" onClick={() => moveStep(idx, -1)} className="text-muted-foreground hover:text-foreground disabled:opacity-30" disabled={idx === 0}>
                          <GripVertical className="h-3 w-3 rotate-180" />
                        </button>
                        <button type="button" onClick={() => moveStep(idx, 1)} className="text-muted-foreground hover:text-foreground disabled:opacity-30" disabled={idx === form.steps.length - 1}>
                          <GripVertical className="h-3 w-3" />
                        </button>
                      </div>
                      <span className="h-6 w-6 rounded-full bg-primary/10 text-primary text-xs font-bold flex items-center justify-center flex-shrink-0">{idx + 1}</span>
                      <span className="text-xs font-medium flex-1">Etapa {idx + 1}</span>
                      <button type="button" onClick={() => removeStep(idx)} className="text-destructive hover:text-destructive p-1">
                        <X className="h-3.5 w-3.5" />
                      </button>
                    </div>
                    <Input className="h-8 text-sm" placeholder="Título da etapa" value={step.title} onChange={e => updateStep(idx, 'title', e.target.value)} />
                    <Input className="h-8 text-sm" placeholder="Descrição (opcional)" value={step.description} onChange={e => updateStep(idx, 'description', e.target.value)} />
                    <div className="grid grid-cols-3 gap-2">
                      <div className="space-y-1">
                        <Label className="text-[10px] text-muted-foreground">Disciplina</Label>
                        <Select value={step.subject || ''} onValueChange={v => {
                          updateStep(idx, 'subject', v);
                          updateStep(idx, 'question_ids', []);
                        }}>
                          <SelectTrigger className="h-8 text-xs"><SelectValue placeholder="Selecionar..." /></SelectTrigger>
                          <SelectContent>
                            {uniqueSubjects.map(s => <SelectItem key={s} value={s}>{s}</SelectItem>)}
                          </SelectContent>
                        </Select>
                      </div>
                      <div className="space-y-1">
                        <Label className="text-[10px] text-muted-foreground">Tópico (opcional)</Label>
                        <Input className="h-8 text-sm" placeholder="Ex: Princípios" value={step.topic || ''} onChange={e => updateStep(idx, 'topic', e.target.value)} />
                      </div>
                      <div className="space-y-1">
                        <Label className="text-[10px] text-muted-foreground">Dificuldade</Label>
                        <Select value={step.difficulty || 'all'} onValueChange={v => updateStep(idx, 'difficulty', v === 'all' ? '' : v)}>
                          <SelectTrigger className="h-8 text-xs"><SelectValue /></SelectTrigger>
                          <SelectContent>
                            <SelectItem value="all">Todas</SelectItem>
                            <SelectItem value="fácil">Fácil</SelectItem>
                            <SelectItem value="médio">Médio</SelectItem>
                            <SelectItem value="difícil">Difícil</SelectItem>
                          </SelectContent>
                        </Select>
                      </div>
                    </div>
                    <div className="grid grid-cols-3 gap-2">
                      <div className="col-span-1 space-y-1">
                        <Label className="text-[10px] text-muted-foreground">Prova (opcional)</Label>
                        <Select value={step.exam_contest_id || ''} onValueChange={v => {
                          const exam = exams.find(e => e.id === v);
                          updateStep(idx, 'exam_contest_id', v);
                          updateStep(idx, 'exam_name', exam?.name || '');
                        }}>
                          <SelectTrigger className="h-8 text-xs"><SelectValue placeholder="Selecionar..." /></SelectTrigger>
                          <SelectContent>{exams.map(e => <SelectItem key={e.id} value={e.id}>{e.name}</SelectItem>)}</SelectContent>
                        </Select>
                      </div>
                      <div className="space-y-1">
                        <Label className="text-[10px] text-muted-foreground">Questões</Label>
                        <Input type="number" className="h-8 text-sm" value={step.estimated_questions} onChange={e => updateStep(idx, 'estimated_questions', Number(e.target.value))} />
                      </div>
                      <div className="space-y-1">
                        <Label className="text-[10px] text-muted-foreground">Minutos</Label>
                        <Input type="number" className="h-8 text-sm" value={step.estimated_time_minutes} onChange={e => updateStep(idx, 'estimated_time_minutes', Number(e.target.value))} />
                      </div>
                    </div>
                    {/* Auto-link or manual question selector */}
                    {(() => {
                      const dynCount = getDynamicQuestionCount(step);
                      return (
                        <div className="space-y-2 rounded-lg border border-border/40 bg-muted/20 p-2.5">
                          <label className="flex items-center justify-between cursor-pointer">
                            <span className="flex items-center gap-1.5 text-[11px] font-medium text-primary">
                              <Link2 className="h-3 w-3" /> Vincular questões automaticamente
                            </span>
                            <input
                              type="checkbox"
                              checked={step.auto_link !== false}
                              onChange={e => updateStep(idx, 'auto_link', e.target.checked)}
                              className="h-3.5 w-3.5 rounded accent-primary"
                            />
                          </label>
                          {step.auto_link !== false ? (
                            <div className="flex items-center gap-2 text-[11px]">
                              <Badge variant="secondary" className="text-[10px] gap-1">
                                <Link2 className="h-2.5 w-2.5" /> {dynCount} questão{dynCount !== 1 ? 'ões' : ''} encontrada{dynCount !== 1 ? 's' : ''}
                              </Badge>
                              <span className="text-muted-foreground">Vinculadas dinamicamente por filtros — novas questões aparecem automaticamente</span>
                            </div>
                          ) : (() => {
                            const stepQuestions = allQuestions.filter(q => q.subject === step.subject && (!step.exam_contest_id || q.exam_contest_id === step.exam_contest_id) && (!step.difficulty || q.difficulty === step.difficulty));
                            const selectedIds = step.question_ids || [];
                            return (
                              <>
                                <div className="flex items-center justify-between">
                                  <Label className="text-[10px] text-muted-foreground">
                                    Selecionar manualmente ({selectedIds.length}/{stepQuestions.length})
                                  </Label>
                                  {stepQuestions.length > 0 && (
                                    <button type="button" className="text-[10px] text-primary hover:underline"
                                      onClick={() => updateStep(idx, 'question_ids', selectedIds.length === stepQuestions.length ? [] : stepQuestions.map(q => q.id))}>
                                      {selectedIds.length === stepQuestions.length ? 'Limpar' : 'Selecionar todas'}
                                    </button>
                                  )}
                                </div>
                                <div className="max-h-28 overflow-y-auto space-y-1">
                                  {stepQuestions.length === 0 ? (
                                    <p className="text-[10px] text-muted-foreground italic py-1">Nenhuma questão ativa para estes filtros</p>
                                  ) : stepQuestions.slice(0, 30).map(q => {
                                    const checked = selectedIds.includes(q.id);
                                    return (
                                      <label key={q.id} className="flex items-start gap-2 cursor-pointer hover:bg-muted/50 rounded p-1">
                                        <input type="checkbox" checked={checked}
                                          onChange={e => updateStep(idx, 'question_ids', e.target.checked ? [...selectedIds, q.id] : selectedIds.filter(id => id !== q.id))}
                                          className="h-3.5 w-3.5 mt-0.5 rounded accent-primary flex-shrink-0" />
                                        <span className="text-[11px] text-muted-foreground line-clamp-2">{q.statement?.substring(0, 80) || 'Sem enunciado'}...</span>
                                      </label>
                                    );
                                  })}
                                </div>
                              </>
                            );
                          })()}
                        </div>
                      );
                    })()}
                  </CardContent>
                </Card>
              ))}
            </div>

            <div className="flex justify-end gap-2 pt-2">
              <Button type="button" variant="outline" onClick={() => setOpen(false)}>Cancelar</Button>
              <Button type="submit" disabled={saveMutation.isPending}>{editing ? 'Salvar' : 'Criar'}</Button>
            </div>
          </form>
        </DialogContent>
      </Dialog>
    </div>
  );
}
