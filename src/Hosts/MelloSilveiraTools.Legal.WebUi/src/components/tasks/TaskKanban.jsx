import React from 'react';
import { Badge } from '@/components/ui/badge';
import { Button } from '@/components/ui/button';
import { cn } from '@/lib/utils';
import { ArrowLeft, ArrowRight, Clock, User } from 'lucide-react';
import { format } from 'date-fns';
import { TASK_PRIORITIES, TASK_STATUS, TASK_STATUS_ORDER, isTaskOverdue } from '@/lib/tasks';

export default function TaskKanban({ tasks, onEdit, onMove }) {
  return (
    <div className="grid grid-cols-1 md:grid-cols-2 xl:grid-cols-4 gap-3">
      {TASK_STATUS_ORDER.map(statusKey => {
        const meta = TASK_STATUS[statusKey];
        const columnTasks = tasks.filter(task => task.status === statusKey);
        const index = TASK_STATUS_ORDER.indexOf(statusKey);
        return (
          <div key={statusKey} className="rounded-xl border bg-muted/30 p-2.5 space-y-2">
            <div className="flex items-center justify-between px-1">
              <div className="flex items-center gap-2">
                <span className={cn('h-2 w-2 rounded-full', meta.dot)} />
                <p className="text-xs font-semibold uppercase tracking-wide">{meta.label}</p>
              </div>
              <span className="text-[11px] text-muted-foreground">{columnTasks.length}</span>
            </div>

            <div className="space-y-2 min-h-[80px]">
              {columnTasks.length === 0 && (
                <p className="text-[11px] text-muted-foreground/70 text-center py-6">Nenhuma tarefa</p>
              )}
              {columnTasks.map(task => {
                const priority = TASK_PRIORITIES[task.priority] || TASK_PRIORITIES.media;
                const overdue = isTaskOverdue(task);
                return (
                  <div key={task.id} className="rounded-lg border bg-card p-2.5 space-y-1.5">
                    <button type="button" onClick={() => onEdit(task)} className="text-left w-full">
                      <p className="text-sm font-medium leading-snug">{task.title}</p>
                    </button>
                    <div className="flex flex-wrap items-center gap-1">
                      <Badge variant="outline" className={cn('text-[10px] border', priority.className)}>{priority.label}</Badge>
                      {task.case_title && <span className="text-[10px] text-muted-foreground truncate max-w-full">{task.case_title}</span>}
                    </div>
                    <div className="flex flex-wrap items-center gap-2 text-[10px] text-muted-foreground">
                      {task.assigned_user_name && (
                        <span className="flex items-center gap-1 truncate"><User className="h-3 w-3" /> {task.assigned_user_name}</span>
                      )}
                      {task.due_date && (
                        <span className={cn('flex items-center gap-1', overdue && 'text-red-600 font-medium')}>
                          <Clock className="h-3 w-3" /> {format(new Date(`${task.due_date}T12:00:00`), 'dd/MM')}
                        </span>
                      )}
                    </div>
                    <div className="flex items-center justify-between pt-1 border-t">
                      <Button
                        variant="ghost" size="icon" className="h-6 w-6"
                        disabled={index === 0}
                        onClick={() => onMove(task, TASK_STATUS_ORDER[index - 1])}
                        aria-label="Etapa anterior"
                      >
                        <ArrowLeft className="h-3 w-3" />
                      </Button>
                      <Button
                        variant="ghost" size="icon" className="h-6 w-6"
                        disabled={index === TASK_STATUS_ORDER.length - 1}
                        onClick={() => onMove(task, TASK_STATUS_ORDER[index + 1])}
                        aria-label="Próxima etapa"
                      >
                        <ArrowRight className="h-3 w-3" />
                      </Button>
                    </div>
                  </div>
                );
              })}
            </div>
          </div>
        );
      })}
    </div>
  );
}
