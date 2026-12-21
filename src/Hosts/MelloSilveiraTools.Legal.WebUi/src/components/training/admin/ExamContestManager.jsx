import React, { useState } from 'react';
import { apiClient } from '@/api/entityClient';
import { useQuery, useMutation, useQueryClient } from '@tanstack/react-query';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { Label } from '@/components/ui/label';
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from '@/components/ui/select';
import { Card, CardContent } from '@/components/ui/card';
import { Dialog, DialogContent, DialogHeader, DialogTitle } from '@/components/ui/dialog';
import { Skeleton } from '@/components/ui/skeleton';
import { Plus, Pencil, Trash2, BookOpen, ToggleLeft, ToggleRight } from 'lucide-react';
import { toast } from 'sonner';
import { useAccessControl } from '@/hooks/useAccessControl';

const typeOptions = [
  { value: 'concurso', label: 'Concurso' }, { value: 'oab', label: 'OAB' },
  { value: 'enem', label: 'ENEM' }, { value: 'vestibular', label: 'Vestibular' },
  { value: 'simulado', label: 'Simulado' }, { value: 'outro', label: 'Outro' },
];
const emptyForm = { name: '', type: 'concurso', organization: '', banca: '', year: '', description: '', subject_area: '', is_active: true };

export default function ExamContestManager() {
  const queryClient = useQueryClient();
  const { currentUser } = useAccessControl();
  const [open, setOpen] = useState(false);
  const [editing, setEditing] = useState(null);
  const [form, setForm] = useState(emptyForm);

  const { data: exams = [], isLoading } = useQuery({
    queryKey: ['all-exams-admin'],
    queryFn: () => apiClient.entities.ExamContest.list('-created_date', 200),
  });

  const saveMutation = useMutation({
    mutationFn: (data) => editing
      ? apiClient.entities.ExamContest.update(editing.id, data)
      : apiClient.entities.ExamContest.create(data),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['all-exams-admin'] });
      queryClient.invalidateQueries({ queryKey: ['exams'] });
      toast.success(editing ? 'Prova atualizada' : 'Prova criada');
      setOpen(false);
      setEditing(null);
      setForm(emptyForm);
    },
  });

  const deleteMutation = useMutation({
    mutationFn: (id) => apiClient.entities.ExamContest.delete(id),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['all-exams-admin'] });
      queryClient.invalidateQueries({ queryKey: ['exams'] });
      toast.success('Prova removida');
    },
  });

  const toggleActiveMutation = useMutation({
    mutationFn: ({ id, is_active }) => apiClient.entities.ExamContest.update(id, { is_active }),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: ['all-exams-admin'] }),
  });

  const openEdit = (exam) => {
    setEditing(exam);
    setForm({ ...emptyForm, ...exam, year: exam.year?.toString() || '' });
    setOpen(true);
  };

  const openCreate = () => {
    setEditing(null);
    setForm(emptyForm);
    setOpen(true);
  };

  const handleSubmit = (e) => {
    e.preventDefault();
    if (!form.name || !form.type) { toast.error('Preencha os campos obrigatórios'); return; }
    const payload = { ...form, year: form.year ? Number(form.year) : undefined };
    if (!editing) payload.company_id = currentUser?.company_id || '';
    saveMutation.mutate(payload);
  };

  const f = (k, v) => setForm(prev => ({ ...prev, [k]: v }));

  return (
    <div className="space-y-4">
      <div className="flex justify-between items-center">
        <p className="text-sm text-muted-foreground">{exams.length} prova{exams.length !== 1 ? 's' : ''} cadastrada{exams.length !== 1 ? 's' : ''}</p>
        <Button onClick={openCreate} size="sm"><Plus className="h-4 w-4 mr-2" /> Nova Prova</Button>
      </div>

      {isLoading ? (
        <div className="space-y-3">{[...Array(3)].map((_, i) => <Skeleton key={i} className="h-20 rounded-xl" />)}</div>
      ) : exams.length === 0 ? (
        <div className="py-16 text-center bg-card rounded-xl border">
          <BookOpen className="h-10 w-10 text-muted-foreground/20 mx-auto mb-2" />
          <p className="text-muted-foreground text-sm">Nenhuma prova cadastrada</p>
        </div>
      ) : (
        <div className="space-y-2">
          {exams.map(exam => (
            <Card key={exam.id} className={`transition-opacity ${!exam.is_active ? 'opacity-50' : ''}`}>
              <CardContent className="flex items-center gap-4 p-4">
                <div className="flex-1 min-w-0">
                  <div className="flex items-center gap-2 flex-wrap">
                    <h4 className="font-semibold text-sm">{exam.name}</h4>
                    {exam.year && <span className="text-xs text-muted-foreground">({exam.year})</span>}
                    {!exam.is_active && <span className="text-[10px] px-2 py-0.5 bg-muted rounded-full text-muted-foreground">Inativo</span>}
                  </div>
                  <p className="text-xs text-muted-foreground mt-0.5">
                    {[exam.banca, exam.organization, exam.subject_area].filter(Boolean).join(' · ')}
                  </p>
                </div>
                <div className="flex items-center gap-1.5 flex-shrink-0">
                  <button onClick={() => toggleActiveMutation.mutate({ id: exam.id, is_active: !exam.is_active })} className="p-1.5 rounded hover:bg-muted text-muted-foreground hover:text-foreground transition-colors">
                    {exam.is_active ? <ToggleRight className="h-4 w-4 text-green-600" /> : <ToggleLeft className="h-4 w-4" />}
                  </button>
                  <Button variant="ghost" size="icon" className="h-8 w-8" onClick={() => openEdit(exam)}><Pencil className="h-3.5 w-3.5" /></Button>
                  <Button variant="ghost" size="icon" className="h-8 w-8 text-destructive hover:text-destructive" onClick={() => { if (confirm('Excluir esta prova?')) deleteMutation.mutate(exam.id); }}><Trash2 className="h-3.5 w-3.5" /></Button>
                </div>
              </CardContent>
            </Card>
          ))}
        </div>
      )}

      <Dialog open={open} onOpenChange={setOpen}>
        <DialogContent className="max-w-lg max-h-[90vh] overflow-y-auto">
          <DialogHeader>
            <DialogTitle className="font-heading">{editing ? 'Editar Prova' : 'Nova Prova'}</DialogTitle>
          </DialogHeader>
          <form onSubmit={handleSubmit} className="space-y-4 mt-2">
            <div className="space-y-1.5">
              <Label>Nome *</Label>
              <Input value={form.name} onChange={e => f('name', e.target.value)} placeholder="Ex: TRF 3ª Região - Analista Judiciário" />
            </div>
            <div className="space-y-1.5">
              <Label>Tipo *</Label>
              <Select value={form.type} onValueChange={v => f('type', v)}>
                <SelectTrigger><SelectValue /></SelectTrigger>
                <SelectContent>{typeOptions.map(o => <SelectItem key={o.value} value={o.value}>{o.label}</SelectItem>)}</SelectContent>
              </Select>
            </div>
            <div className="grid grid-cols-2 gap-3">
              <div className="space-y-1.5">
                <Label>Banca</Label>
                <Input value={form.banca} onChange={e => f('banca', e.target.value)} placeholder="CESPE, FCC, FGV..." />
              </div>
              <div className="space-y-1.5">
                <Label>Ano</Label>
                <Input type="number" value={form.year} onChange={e => f('year', e.target.value)} placeholder="2024" />
              </div>
            </div>
            <div className="space-y-1.5">
              <Label>Órgão / Instituição</Label>
              <Input value={form.organization} onChange={e => f('organization', e.target.value)} placeholder="Ex: TRF, STJ, INSS" />
            </div>
            <div className="space-y-1.5">
              <Label>Área do Conhecimento</Label>
              <Input value={form.subject_area} onChange={e => f('subject_area', e.target.value)} placeholder="Ex: Direito Civil, Constitucional" />
            </div>
            <div className="space-y-1.5">
              <Label>Descrição</Label>
              <textarea value={form.description} onChange={e => f('description', e.target.value)} placeholder="Informações sobre a prova..." className="w-full min-h-20 p-2.5 text-sm rounded-lg border border-input bg-background resize-y focus:outline-none focus:ring-1 focus:ring-ring" />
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
