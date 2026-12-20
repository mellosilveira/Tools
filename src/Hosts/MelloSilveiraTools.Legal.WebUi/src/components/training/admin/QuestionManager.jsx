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
import { Plus, Pencil, Trash2, FileQuestion, Search } from 'lucide-react';
import { toast } from 'sonner';
import QuestionForm from './QuestionForm';

export default function QuestionManager() {
  const queryClient = useQueryClient();
  const [open, setOpen] = useState(false);
  const [editing, setEditing] = useState(null);
  const [search, setSearch] = useState('');
  const [filterType, setFilterType] = useState('all');
  const [filterExam, setFilterExam] = useState('all');

  const { data: questions = [], isLoading } = useQuery({
    queryKey: ['all-questions-admin'],
    queryFn: () => apiClient.entities.Question.list('-created_date', 500),
  });

  const { data: exams = [] } = useQuery({
    queryKey: ['all-exams-admin'],
    queryFn: () => apiClient.entities.ExamContest.list('-created_date', 200),
  });

  const deleteMutation = useMutation({
    mutationFn: (id) => apiClient.entities.Question.delete(id),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['all-questions-admin'] });
      toast.success('Questão removida');
    },
  });

  const openCreate = () => { setEditing(null); setOpen(true); };
  const openEdit = (q) => { setEditing(q); setOpen(true); };

  const filtered = questions.filter(q => {
    const matchSearch = !search || q.statement?.toLowerCase().includes(search.toLowerCase()) || q.subject?.toLowerCase().includes(search.toLowerCase());
    const matchType = filterType === 'all' || q.question_type === filterType;
    const matchExam = filterExam === 'all' || q.exam_contest_id === filterExam;
    return matchSearch && matchType && matchExam;
  });

  return (
    <div className="space-y-4">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <p className="text-sm text-muted-foreground">{questions.length} questão(ões) cadastrada(s)</p>
        <Button onClick={openCreate} size="sm"><Plus className="h-4 w-4 mr-2" /> Nova Questão</Button>
      </div>

      <div className="flex flex-wrap gap-3">
        <div className="relative flex-1 min-w-48">
          <Search className="absolute left-3 top-1/2 -translate-y-1/2 h-3.5 w-3.5 text-muted-foreground" />
          <Input className="pl-8 h-8 text-sm" placeholder="Buscar questão..." value={search} onChange={e => setSearch(e.target.value)} />
        </div>
        <Select value={filterType} onValueChange={setFilterType}>
          <SelectTrigger className="w-36 h-8 text-sm"><SelectValue placeholder="Tipo" /></SelectTrigger>
          <SelectContent>
            <SelectItem value="all">Todos os tipos</SelectItem>
            <SelectItem value="objetiva">Objetiva</SelectItem>
            <SelectItem value="discursiva">Discursiva</SelectItem>
          </SelectContent>
        </Select>
        <Select value={filterExam} onValueChange={setFilterExam}>
          <SelectTrigger className="w-44 h-8 text-sm"><SelectValue placeholder="Prova" /></SelectTrigger>
          <SelectContent>
            <SelectItem value="all">Todas as provas</SelectItem>
            {exams.map(e => <SelectItem key={e.id} value={e.id}>{e.name}</SelectItem>)}
          </SelectContent>
        </Select>
      </div>

      {isLoading ? (
        <div className="space-y-2">{[...Array(4)].map((_, i) => <Skeleton key={i} className="h-20 rounded-xl" />)}</div>
      ) : filtered.length === 0 ? (
        <div className="py-16 text-center bg-card rounded-xl border">
          <FileQuestion className="h-10 w-10 text-muted-foreground/20 mx-auto mb-2" />
          <p className="text-muted-foreground text-sm">Nenhuma questão encontrada</p>
        </div>
      ) : (
        <div className="space-y-2">
          {filtered.map(q => {
            const exam = exams.find(e => e.id === q.exam_contest_id);
            return (
              <Card key={q.id} className={!q.is_active ? 'opacity-50' : ''}>
                <CardContent className="flex items-start gap-3 p-4">
                  <div className="flex-1 min-w-0">
                    <div className="flex items-center gap-2 mb-1 flex-wrap">
                      <Badge variant="outline" className="text-[10px]">{q.question_type === 'objetiva' ? 'Objetiva' : 'Discursiva'}</Badge>
                      {q.difficulty && <Badge variant="outline" className="text-[10px]">{q.difficulty}</Badge>}
                      {q.subject && <span className="text-[10px] text-muted-foreground">{q.subject}</span>}
                      {exam && <span className="text-[10px] text-primary/70">{exam.name}</span>}
                    </div>
                    <p className="text-sm line-clamp-2 text-foreground">{q.statement}</p>
                  </div>
                  <div className="flex items-center gap-1 flex-shrink-0">
                    <Button variant="ghost" size="icon" className="h-8 w-8" onClick={() => openEdit(q)}><Pencil className="h-3.5 w-3.5" /></Button>
                    <Button variant="ghost" size="icon" className="h-8 w-8 text-destructive hover:text-destructive" onClick={() => { if (confirm('Excluir esta questão?')) deleteMutation.mutate(q.id); }}><Trash2 className="h-3.5 w-3.5" /></Button>
                  </div>
                </CardContent>
              </Card>
            );
          })}
        </div>
      )}

      <Dialog open={open} onOpenChange={setOpen}>
        <DialogContent className="max-w-2xl max-h-[90vh] overflow-y-auto">
          <DialogHeader>
            <DialogTitle className="font-heading">{editing ? 'Editar Questão' : 'Nova Questão'}</DialogTitle>
          </DialogHeader>
          <QuestionForm
            question={editing}
            exams={exams}
            onSuccess={() => {
              queryClient.invalidateQueries({ queryKey: ['all-questions-admin'] });
              setOpen(false);
            }}
            onCancel={() => setOpen(false)}
          />
        </DialogContent>
      </Dialog>
    </div>
  );
}
