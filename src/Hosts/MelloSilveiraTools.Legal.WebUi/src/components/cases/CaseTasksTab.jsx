import React, { useMemo, useState } from 'react';
import { apiClient } from '@/api/entityClient';
import { useQuery, useQueryClient } from '@tanstack/react-query';
import { Button } from '@/components/ui/button';
import { Skeleton } from '@/components/ui/skeleton';
import { ClipboardList, ListChecks, Plus } from 'lucide-react';
import TaskRow from '@/components/tasks/TaskRow';
import TaskFormDialog from '@/components/tasks/TaskFormDialog';
import ApplyChecklistDialog from '@/components/tasks/ApplyChecklistDialog';
import TaskTimeEntryDialog from '@/components/tasks/TaskTimeEntryDialog';
import { useAccessControl } from '@/hooks/useAccessControl';
import { toast } from 'sonner';

export default function CaseTasksTab({ legalCase }) {
  const queryClient = useQueryClient();
  const { currentUser, canCreateDocument, canDeleteProfessional } = useAccessControl();
  const [formOpen, setFormOpen] = useState(false);
  const [editing, setEditing] = useState(null);
  const [kitsOpen, setKitsOpen] = useState(false);
  const [timeTask, setTimeTask] = useState(null);

  const { data: tasks = [], isLoading } = useQuery({
    queryKey: ['case-tasks', legalCase.id],
    queryFn: async () => {
      const page = await apiClient.entities.CaseTask.filter(
        { case_id: legalCase.id },
        { sort: 'created_at', limit: 200 }
      );
      return page?.items || [];
    },
    enabled: !!legalCase?.id,
  });

  const summary = useMemo(() => ({
    total: tasks.length,
    done: tasks.filter(task => task.status === 'concluida').length,
  }), [tasks]);

  const invalidate = () => {
    queryClient.invalidateQueries({ queryKey: ['case-tasks', legalCase.id] });
    queryClient.invalidateQueries({ queryKey: ['team-tasks'] });
  };

  const toggleTask = async (task) => {
    const now = new Date().toISOString();
    const completing = task.status !== 'concluida';
    try {
      await apiClient.entities.CaseTask.update(task.id, {
        status: completing ? 'concluida' : 'a_fazer',
        completed_at: completing ? now : null,
        completed_by_user_id: completing ? (currentUser?.id || '') : '',
      });
      invalidate();
      if (completing) toast.success('Tarefa concluída — registre as horas no timesheet se quiser');
    } catch (error) {
      toast.error('Sem permissão para atualizar esta tarefa');
    }
  };

  const removeTask = async (task) => {
    if (!confirm(`Excluir a tarefa "${task.title}"?`)) return;
    try {
      await apiClient.entities.CaseTask.delete(task.id);
      invalidate();
      toast.success('Tarefa removida');
    } catch (error) {
      toast.error('Sem permissão para remover esta tarefa');
    }
  };

  const openNew = () => { setEditing(null); setFormOpen(true); };
  const openEdit = (task) => { setEditing(task); setFormOpen(true); };

  return (
    <div className="space-y-4">
      <div className="flex flex-wrap items-center justify-between gap-2">
        <div>
          <p className="font-heading text-base font-semibold flex items-center gap-2">
            <ClipboardList className="h-4 w-4 text-primary/70" /> Tarefas do processo
          </p>
          <p className="text-xs text-muted-foreground">
            {summary.done} de {summary.total} concluídas
          </p>
        </div>
        {canCreateDocument && (
          <div className="flex flex-wrap gap-2">
            <Button variant="outline" size="sm" onClick={() => setKitsOpen(true)}>
              <ListChecks className="h-3.5 w-3.5 mr-1.5" /> Aplicar Checklist Padrão
            </Button>
            <Button size="sm" onClick={openNew}>
              <Plus className="h-3.5 w-3.5 mr-1.5" /> Nova Tarefa
            </Button>
          </div>
        )}
      </div>

      {isLoading ? (
        <div className="space-y-2">
          <Skeleton className="h-16 rounded-xl" />
          <Skeleton className="h-16 rounded-xl" />
        </div>
      ) : tasks.length === 0 ? (
        <div className="py-14 text-center rounded-xl border bg-card">
          <ClipboardList className="h-10 w-10 text-muted-foreground/25 mx-auto mb-2" />
          <p className="text-sm text-muted-foreground">Nenhuma tarefa neste processo</p>
          <p className="text-xs text-muted-foreground/70 mt-1">
            Use um checklist padrão para montar a fase processual em um clique.
          </p>
        </div>
      ) : (
        <div className="space-y-2">
          {tasks.map(task => (
            <TaskRow
              key={task.id}
              task={task}
              onEdit={openEdit}
              onDelete={removeTask}
              onToggle={toggleTask}
              onTimesheet={setTimeTask}
              canDelete={canDeleteProfessional}
            />
          ))}
        </div>
      )}

      <TaskFormDialog
        open={formOpen}
        onOpenChange={setFormOpen}
        task={editing}
        legalCase={legalCase}
      />
      <ApplyChecklistDialog open={kitsOpen} onOpenChange={setKitsOpen} legalCase={legalCase} />
      <TaskTimeEntryDialog
        open={!!timeTask}
        onOpenChange={(value) => !value && setTimeTask(null)}
        task={timeTask}
      />
    </div>
  );
}
