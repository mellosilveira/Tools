import React, { useEffect, useState } from 'react';
import { apiClient } from '@/api/entityClient';
import { useQueryClient } from '@tanstack/react-query';
import { Dialog, DialogContent, DialogDescription, DialogHeader, DialogTitle } from '@/components/ui/dialog';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { Label } from '@/components/ui/label';
import { Textarea } from '@/components/ui/textarea';
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from '@/components/ui/select';
import { Loader2, Plus, Save } from 'lucide-react';
import UserSelect from '@/components/common/UserSelect';
import { useAccessControl } from '@/hooks/useAccessControl';
import { TASK_PRIORITIES, TASK_STATUS, TASK_TYPES } from '@/lib/tasks';
import { toast } from 'sonner';

const buildInitial = (task, legalCase, defaults, user) => ({
  title: task?.title || '',
  description: task?.description || '',
  task_type: task?.task_type || 'administrativo',
  priority: task?.priority || 'media',
  status: task?.status || 'a_fazer',
  due_date: task?.due_date || '',
  assigned_user_id: task?.assigned_user_id || defaults?.assigned_user_id || user?.id || '',
  assigned_user_name: task?.assigned_user_name || defaults?.assigned_user_name || user?.full_name || '',
});

export default function TaskFormDialog({ open, onOpenChange, task, legalCase, defaults }) {
  const queryClient = useQueryClient();
  const { currentUser } = useAccessControl();
  const [form, setForm] = useState(() => buildInitial(task, legalCase, defaults, currentUser));
  const [saving, setSaving] = useState(false);

  useEffect(() => {
    if (open) setForm(buildInitial(task, legalCase, defaults, currentUser));
  }, [open, task?.id]);

  const set = (field, value) => setForm(prev => ({ ...prev, [field]: value }));

  const companyId = currentUser?.company_id || currentUser?.data?.company_id || '';

  const handleSubmit = async (event) => {
    event.preventDefault();
    if (!form.title.trim()) {
      toast.error('Informe o título da tarefa');
      return;
    }
    setSaving(true);
    const now = new Date().toISOString();
    const payload = {
      company_id: task?.company_id || companyId,
      title: form.title.trim(),
      description: form.description.trim(),
      task_type: form.task_type,
      priority: form.priority,
      status: form.status,
      due_date: form.due_date || undefined,
      assigned_user_id: form.assigned_user_id || '',
      assigned_user_name: form.assigned_user_name || '',
      case_id: task?.case_id || legalCase?.id || defaults?.case_id || '',
      case_title: task?.case_title || legalCase?.title || defaults?.case_title || '',
      client_id: task?.client_id || legalCase?.client_id || defaults?.client_id || '',
      client_name: task?.client_name || legalCase?.client_name || defaults?.client_name || '',
      confidentiality_level: task?.confidentiality_level || legalCase?.confidentiality_level || 'interno',
      created_at: task?.created_at || now,
      completed_at: form.status === 'concluida' ? (task?.completed_at || now) : null,
    };
    if (form.status === 'concluida' && !task?.completed_by_user_id) {
      payload.completed_by_user_id = currentUser?.id || '';
    }

    try {
      if (task?.id) {
        await apiClient.entities.CaseTask.update(task.id, payload);
      } else {
        await apiClient.entities.CaseTask.create(payload);
      }
      queryClient.invalidateQueries({ queryKey: ['case-tasks'] });
      queryClient.invalidateQueries({ queryKey: ['team-tasks'] });
      toast.success(task?.id ? 'Tarefa atualizada' : 'Tarefa criada');
      onOpenChange(false);
    } catch (error) {
      toast.error('Sem permissão para salvar esta tarefa');
    } finally {
      setSaving(false);
    }
  };

  return (
    <Dialog open={open} onOpenChange={onOpenChange}>
      <DialogContent className="max-w-xl max-h-[90vh] overflow-y-auto">
        <DialogHeader>
          <DialogTitle className="font-heading">{task?.id ? 'Editar Tarefa' : 'Nova Tarefa'}</DialogTitle>
          <DialogDescription>
            {legalCase?.title || task?.case_title || 'Tarefa avulsa da equipe'}
          </DialogDescription>
        </DialogHeader>

        <form onSubmit={handleSubmit} className="space-y-4">
          <div className="space-y-2">
            <Label htmlFor="task-title">Título *</Label>
            <Input id="task-title" value={form.title} onChange={e => set('title', e.target.value)} placeholder="Ex: Redigir petição inicial" />
          </div>

          <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
            <div className="space-y-2">
              <Label>Tipo</Label>
              <Select value={form.task_type} onValueChange={value => set('task_type', value)}>
                <SelectTrigger><SelectValue /></SelectTrigger>
                <SelectContent>
                  {Object.entries(TASK_TYPES).map(([value, label]) => <SelectItem key={value} value={value}>{label}</SelectItem>)}
                </SelectContent>
              </Select>
            </div>
            <div className="space-y-2">
              <Label>Prioridade</Label>
              <Select value={form.priority} onValueChange={value => set('priority', value)}>
                <SelectTrigger><SelectValue /></SelectTrigger>
                <SelectContent>
                  {Object.entries(TASK_PRIORITIES).map(([value, meta]) => <SelectItem key={value} value={value}>{meta.label}</SelectItem>)}
                </SelectContent>
              </Select>
            </div>
            <div className="space-y-2">
              <Label>Situação</Label>
              <Select value={form.status} onValueChange={value => set('status', value)}>
                <SelectTrigger><SelectValue /></SelectTrigger>
                <SelectContent>
                  {Object.entries(TASK_STATUS).map(([value, meta]) => <SelectItem key={value} value={value}>{meta.label}</SelectItem>)}
                </SelectContent>
              </Select>
            </div>
            <div className="space-y-2">
              <Label htmlFor="task-due">Prazo (opcional)</Label>
              <Input id="task-due" type="date" value={form.due_date || ''} onChange={e => set('due_date', e.target.value)} />
            </div>
            <div className="space-y-2 sm:col-span-2">
              <Label>Responsável</Label>
              <UserSelect
                value={form.assigned_user_id || form.assigned_user_name}
                onChange={(value, user) => setForm(prev => ({
                  ...prev,
                  assigned_user_id: user?.id || (user ? '' : prev.assigned_user_id),
                  assigned_user_name: user?.full_name || user?.email || value || '',
                }))}
                placeholder="Selecione o responsável"
              />
            </div>
          </div>

          <div className="space-y-2">
            <Label htmlFor="task-description">Instruções</Label>
            <Textarea id="task-description" rows={3} value={form.description} onChange={e => set('description', e.target.value)} placeholder="O que precisa ser feito e quais anexos consultar..." />
          </div>

          <div className="flex justify-end gap-2 pt-2">
            <Button type="button" variant="outline" onClick={() => onOpenChange(false)} disabled={saving}>Cancelar</Button>
            <Button type="submit" disabled={saving}>
              {saving
                ? <Loader2 className="h-4 w-4 mr-2 animate-spin" />
                : task?.id ? <Save className="h-4 w-4 mr-2" /> : <Plus className="h-4 w-4 mr-2" />}
              {task?.id ? 'Salvar tarefa' : 'Criar tarefa'}
            </Button>
          </div>
        </form>
      </DialogContent>
    </Dialog>
  );
}
