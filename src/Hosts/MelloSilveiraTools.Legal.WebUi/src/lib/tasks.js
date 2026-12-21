import { isBefore, parseISO, startOfDay } from 'date-fns';

export const TASK_TYPES = {
  peticao: 'Petição',
  pesquisa: 'Pesquisa',
  diligencia: 'Diligência',
  revisao: 'Revisão',
  atendimento: 'Atendimento',
  administrativo: 'Administrativo',
};

export const TASK_PRIORITIES = {
  baixa: { label: 'Baixa', className: 'bg-muted text-muted-foreground border-border' },
  media: { label: 'Média', className: 'bg-sky-50 text-sky-700 border-sky-200' },
  alta: { label: 'Alta', className: 'bg-amber-50 text-amber-700 border-amber-200' },
  critica: { label: 'Crítica', className: 'bg-red-50 text-red-700 border-red-200' },
};

export const TASK_STATUS = {
  a_fazer: { label: 'A Fazer', className: 'bg-muted text-muted-foreground border-border', dot: 'bg-muted-foreground/40' },
  em_andamento: { label: 'Em Andamento', className: 'bg-sky-50 text-sky-700 border-sky-200', dot: 'bg-sky-500' },
  em_revisao: { label: 'Em Revisão', className: 'bg-amber-50 text-amber-700 border-amber-200', dot: 'bg-amber-500' },
  concluida: { label: 'Concluída', className: 'bg-emerald-50 text-emerald-700 border-emerald-200', dot: 'bg-emerald-500' },
};

export const TASK_STATUS_ORDER = ['a_fazer', 'em_andamento', 'em_revisao', 'concluida'];

export const isTaskOverdue = (task) => {
  if (!task?.due_date || task.status === 'concluida') return false;
  const due = parseISO(task.due_date);
  return !Number.isNaN(due.getTime()) && isBefore(due, startOfDay(new Date()));
};

export const nextStatus = (status) => {
  const index = TASK_STATUS_ORDER.indexOf(status);
  return TASK_STATUS_ORDER[Math.min(index + 1, TASK_STATUS_ORDER.length - 1)];
};

export const previousStatus = (status) => {
  const index = TASK_STATUS_ORDER.indexOf(status);
  return TASK_STATUS_ORDER[Math.max(index - 1, 0)];
};

export const applyTaskFilters = (tasks, filters = {}) => {
  const { mine, userId, assignedName, caseId, priority, overdueOnly, search } = filters;
  const term = (search || '').trim().toLowerCase();
  return tasks.filter(task => {
    if (mine && task.assigned_user_id !== userId) return false;
    if (assignedName && task.assigned_user_name !== assignedName) return false;
    if (caseId && task.case_id !== caseId) return false;
    if (priority && task.priority !== priority) return false;
    if (overdueOnly && !isTaskOverdue(task)) return false;
    if (term && !`${task.title} ${task.case_title || ''} ${task.client_name || ''}`.toLowerCase().includes(term)) return false;
    return true;
  });
};
