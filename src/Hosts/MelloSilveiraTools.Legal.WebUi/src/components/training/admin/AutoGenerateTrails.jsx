import React, { useState } from 'react';
import { useQuery, useMutation, useQueryClient } from '@tanstack/react-query';
import { apiClient } from '@/api/entityClient';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { Label } from '@/components/ui/label';
import { Badge } from '@/components/ui/badge';
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from '@/components/ui/select';
import { Dialog, DialogContent, DialogHeader, DialogTitle } from '@/components/ui/dialog';
import { Wand2, X } from 'lucide-react';
import { toast } from 'sonner';
import { useAccessControl } from '@/hooks/useAccessControl';

const difficultyOptions = [
  { value: '', label: 'Todas as dificuldades' },
  { value: 'fácil', label: 'Fácil' },
  { value: 'médio', label: 'Médio' },
  { value: 'difícil', label: 'Difícil' },
];

export default function AutoGenerateTrails({ open, onOpenChange }) {
  const queryClient = useQueryClient();
  const { currentUser } = useAccessControl();
  const [title, setTitle] = useState('');
  const [description, setDescription] = useState('');
  const [selectedSubjects, setSelectedSubjects] = useState([]);
  const [difficulty, setDifficulty] = useState('');

  const { data: allQuestions = [] } = useQuery({
    queryKey: ['all-questions-autogen'],
    queryFn: () => apiClient.entities.Question.filter({ is_active: true }, '-created_date', 500),
    enabled: open,
  });

  const uniqueSubjects = [...new Set(allQuestions.map(q => q.subject).filter(Boolean))].sort();

  const getQuestionCount = (subject) => {
    return allQuestions.filter(q => {
      if (q.subject !== subject) return false;
      if (difficulty && q.difficulty !== difficulty) return false;
      return true;
    }).length;
  };

  const generateMutation = useMutation({
    mutationFn: (data) => apiClient.entities.StudyTrail.create(data),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['all-trails-admin'] });
      queryClient.invalidateQueries({ queryKey: ['study-trails'] });
      queryClient.invalidateQueries({ queryKey: ['suggested-trails'] });
      toast.success('Trilha gerada automaticamente');
      onOpenChange(false);
      setTitle('');
      setDescription('');
      setSelectedSubjects([]);
      setDifficulty('');
    },
  });

  const toggleSubject = (subj) => {
    setSelectedSubjects(prev =>
      prev.includes(subj) ? prev.filter(s => s !== subj) : [...prev, subj]
    );
  };

  const handleGenerate = (e) => {
    e.preventDefault();
    if (!title) { toast.error('Informe o título da trilha'); return; }
    if (selectedSubjects.length === 0) { toast.error('Selecione ao menos uma disciplina'); return; }

    const steps = selectedSubjects.map((subject, idx) => {
      const count = getQuestionCount(subject);
      return {
        step_number: idx + 1,
        title: subject,
        description: `Questões de ${subject}${difficulty ? ` — nível ${difficulty}` : ''}`,
        subject,
        difficulty: difficulty || undefined,
        auto_link: true,
        question_ids: [],
        estimated_questions: count,
        estimated_time_minutes: 0,
      };
    });

    generateMutation.mutate({
      title,
      description: description || `Trilha gerada automaticamente com ${selectedSubjects.length} disciplina(s).`,
      category: 'outro',
      is_active: true,
      is_suggested: false,
      auto_generated: true,
      steps,
      company_id: currentUser?.company_id || '',
    });
  };

  return (
    <Dialog open={open} onOpenChange={onOpenChange}>
      <DialogContent className="max-w-xl max-h-[90vh] overflow-y-auto">
        <DialogHeader>
          <DialogTitle className="font-heading flex items-center gap-2">
            <Wand2 className="h-5 w-5 text-primary" /> Gerar Trilha por Disciplina
          </DialogTitle>
          <p className="text-sm text-muted-foreground">
            As etapas vinculam automaticamente todas as questões (existentes e futuras) de cada disciplina selecionada.
          </p>
        </DialogHeader>
        <form onSubmit={handleGenerate} className="space-y-4 mt-2">
          <div className="space-y-1.5">
            <Label>Título *</Label>
            <Input value={title} onChange={e => setTitle(e.target.value)} placeholder="Ex: Revisão por Disciplina" />
          </div>
          <div className="space-y-1.5">
            <Label>Descrição (opcional)</Label>
            <Input value={description} onChange={e => setDescription(e.target.value)} placeholder="Descrição da trilha..." />
          </div>
          <div className="space-y-1.5">
            <Label>Grau de dificuldade</Label>
            <Select value={difficulty} onValueChange={v => setDifficulty(v === 'all' ? '' : v)}>
              <SelectTrigger><SelectValue /></SelectTrigger>
              <SelectContent>
                {difficultyOptions.map(o => (
                  <SelectItem key={o.value || 'all'} value={o.value || 'all'}>{o.label}</SelectItem>
                ))}
              </SelectContent>
            </Select>
            <p className="text-xs text-muted-foreground">Selecione "Todas" para incluir questões de qualquer nível</p>
          </div>
          <div className="space-y-2">
            <Label>Disciplinas *</Label>
            <p className="text-xs text-muted-foreground">Selecione as disciplinas para gerar uma etapa cada</p>
            {uniqueSubjects.length === 0 ? (
              <p className="text-xs text-muted-foreground italic py-3 text-center">Nenhuma disciplina com questões cadastradas</p>
            ) : (
              <div className="max-h-52 overflow-y-auto space-y-1 rounded-lg border border-border p-2">
                {uniqueSubjects.map(subj => {
                  const count = getQuestionCount(subj);
                  const isSelected = selectedSubjects.includes(subj);
                  return (
                    <label
                      key={subj}
                      className={`flex items-center justify-between gap-2 p-2 rounded-lg cursor-pointer transition-colors ${
                        isSelected ? 'bg-primary/10 border border-primary/30' : 'hover:bg-muted/50 border border-transparent'
                      }`}
                    >
                      <div className="flex items-center gap-2">
                        <input
                          type="checkbox"
                          checked={isSelected}
                          onChange={() => toggleSubject(subj)}
                          className="h-4 w-4 rounded accent-primary"
                        />
                        <span className="text-sm font-medium">{subj}</span>
                      </div>
                      <Badge variant={count > 0 ? 'secondary' : 'outline'} className="text-[10px]">
                        {count} questão{count !== 1 ? 'ões' : ''}
                      </Badge>
                    </label>
                  );
                })}
              </div>
            )}
          </div>

          {selectedSubjects.length > 0 && (
            <div className="rounded-lg bg-primary/5 border border-primary/20 p-3">
              <p className="text-xs font-medium text-primary mb-1">
                {selectedSubjects.length} etapa{selectedSubjects.length !== 1 ? 's' : ''} será{selectedSubjects.length !== 1 ? 'ão' : ''} criada{selectedSubjects.length !== 1 ? 's' : ''}
              </p>
              <p className="text-xs text-muted-foreground">
                Questões serão vinculadas dinamicamente — novas questões cadastradas aparecerão automaticamente.
              </p>
            </div>
          )}

          <div className="flex justify-end gap-2 pt-2">
            <Button type="button" variant="outline" onClick={() => onOpenChange(false)}>Cancelar</Button>
            <Button type="submit" disabled={generateMutation.isPending || selectedSubjects.length === 0} className="gap-2">
              <Wand2 className="h-4 w-4" /> Gerar Trilha
            </Button>
          </div>
        </form>
      </DialogContent>
    </Dialog>
  );
}
