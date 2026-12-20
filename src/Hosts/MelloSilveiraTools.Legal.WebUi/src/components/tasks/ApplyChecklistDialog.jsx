import React, { useState } from 'react';
import { apiClient } from '@/api/entityClient';
import { useQueryClient } from '@tanstack/react-query';
import { Dialog, DialogContent, DialogDescription, DialogHeader, DialogTitle } from '@/components/ui/dialog';
import { Button } from '@/components/ui/button';
import { Loader2, ListChecks } from 'lucide-react';
import { CHECKLIST_KITS } from '@/lib/checklists';
import { useAccessControl } from '@/hooks/useAccessControl';
import { toast } from 'sonner';

export default function ApplyChecklistDialog({ open, onOpenChange, legalCase }) {
  const queryClient = useQueryClient();
  const { currentUser } = useAccessControl();
  const [busyKit, setBusyKit] = useState('');

  const applyKit = async (kit) => {
    setBusyKit(kit.id);
    const now = new Date().toISOString();
    const companyId = currentUser?.company_id || currentUser?.data?.company_id || '';
    try {
      await apiClient.entities.CaseTask.bulkCreate(kit.tasks.map(task => ({
        company_id: companyId,
        case_id: legalCase.id,
        case_title: legalCase.title,
        client_id: legalCase.client_id || '',
        client_name: legalCase.client_name || '',
        title: task.title,
        task_type: task.task_type,
        priority: task.priority,
        status: 'a_fazer',
        assigned_user_id: legalCase.responsible_user_id || '',
        assigned_user_name: '',
        confidentiality_level: legalCase.confidentiality_level || 'interno',
        created_at: now,
      })));
      queryClient.invalidateQueries({ queryKey: ['case-tasks'] });
      queryClient.invalidateQueries({ queryKey: ['team-tasks'] });
      toast.success(`${kit.tasks.length} tarefas criadas — ${kit.name}`);
      onOpenChange(false);
    } catch (error) {
      toast.error('Não foi possível aplicar o checklist');
    } finally {
      setBusyKit('');
    }
  };

  return (
    <Dialog open={open} onOpenChange={onOpenChange}>
      <DialogContent className="max-w-2xl max-h-[90vh] overflow-y-auto">
        <DialogHeader>
          <DialogTitle className="font-heading flex items-center gap-2">
            <ListChecks className="h-4 w-4 text-primary/70" /> Aplicar Checklist Padrão
          </DialogTitle>
          <DialogDescription>
            As tarefas são criadas em lote, vinculadas a este processo e herdando o nível de confidencialidade dele.
          </DialogDescription>
        </DialogHeader>

        <div className="space-y-3">
          {CHECKLIST_KITS.map(kit => (
            <div key={kit.id} className="rounded-xl border p-3 space-y-2">
              <div className="flex items-start justify-between gap-3">
                <div className="min-w-0">
                  <p className="text-sm font-semibold">{kit.name}</p>
                  <p className="text-xs text-muted-foreground">{kit.description}</p>
                </div>
                <Button size="sm" onClick={() => applyKit(kit)} disabled={Boolean(busyKit)} className="flex-shrink-0">
                  {busyKit === kit.id ? <Loader2 className="h-3.5 w-3.5 mr-1.5 animate-spin" /> : <ListChecks className="h-3.5 w-3.5 mr-1.5" />}
                  Aplicar
                </Button>
              </div>
              <ol className="text-[11px] text-muted-foreground list-decimal pl-4 space-y-0.5">
                {kit.tasks.map(task => <li key={task.title}>{task.title}</li>)}
              </ol>
            </div>
          ))}
        </div>
      </DialogContent>
    </Dialog>
  );
}
