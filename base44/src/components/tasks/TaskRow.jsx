import React from 'react';
import { Badge } from '@/components/ui/badge';
import { Button } from '@/components/ui/button';
import { cn } from '@/lib/utils';
import { CheckCircle2, Circle, Clock, Pencil, Timer, Trash2, User } from 'lucide-react';
import { format } from 'date-fns';
import { TASK_PRIORITIES, TASK_STATUS, TASK_TYPES, isTaskOverdue } from '@/lib/tasks';

export default function TaskRow({ task, onEdit, onDelete, onToggle, onTimesheet, canDelete = false, showCase = false }) {
  const overdue = isTaskOverdue(task);
  const done = task.status === 'concluida';
  const priority = TASK_PRIORITIES[task.priority] || TASK_PRIORITIES.media;
  const status = TASK_STATUS[task.status] || TASK_STATUS.a_fazer;

  return (
    <div className={cn('flex items-start gap-3 rounded-xl border bg-card p-3', done && 'opacity-70')}>
      <button
        type="button"
        onClick={() => onToggle(task)}
        className="mt-0.5 text-muted-foreground hover:text-primary transition-colors"
        aria-label={done ? 'Reabrir tarefa' : 'Concluir tarefa'}
      >
        {done ? <CheckCircle2 className="h-5 w-5 text-emerald-600" /> : <Circle className="h-5 w-5" />}
      </button>

      <div className="min-w-0 flex-1 space-y-1">
        <div className="flex flex-wrap items-center gap-1.5">
          <p className={cn('text-sm font-medium', done && 'line-through')}>{task.title}</p>
          <Badge variant="outline" className={cn('text-[10px] border', priority.className)}>{priority.label}</Badge>
          <Badge variant="outline" className={cn('text-[10px] border', status.className)}>{status.label}</Badge>
          <Badge variant="outline" className="text-[10px]">{TASK_TYPES[task.task_type] || 'Tarefa'}</Badge>
        </div>

        {task.description && <p className="text-xs text-muted-foreground line-clamp-2">{task.description}</p>}

        <div className="flex flex-wrap items-center gap-3 text-[11px] text-muted-foreground">
          {showCase && (task.case_title || task.client_name) && (
            <span className="truncate">{task.case_title || task.client_name}</span>
          )}
          {task.assigned_user_name && (
            <span className="flex items-center gap-1"><User className="h-3 w-3" /> {task.assigned_user_name}</span>
          )}
          {task.due_date && (
            <span className={cn('flex items-center gap-1', overdue && 'text-red-600 font-medium')}>
              <Clock className="h-3 w-3" /> {format(new Date(`${task.due_date}T12:00:00`), 'dd/MM/yyyy')}
              {overdue && ' · atrasada'}
            </span>
          )}
        </div>
      </div>

      <div className="flex items-center gap-1 flex-shrink-0">
        {done && task.case_id && (
          <Button variant="ghost" size="sm" className="h-7 px-2 text-[11px]" onClick={() => onTimesheet(task)}>
            <Timer className="h-3.5 w-3.5 mr-1" /> Registrar no Timesheet
          </Button>
        )}
        <Button variant="ghost" size="icon" className="h-7 w-7" onClick={() => onEdit(task)} aria-label="Editar tarefa">
          <Pencil className="h-3.5 w-3.5" />
        </Button>
        {canDelete && (
          <Button variant="ghost" size="icon" className="h-7 w-7 text-destructive" onClick={() => onDelete(task)} aria-label="Excluir tarefa">
            <Trash2 className="h-3.5 w-3.5" />
          </Button>
        )}
      </div>
    </div>
  );
}
