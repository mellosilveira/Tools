import React, { useMemo, useState } from 'react';
import { apiClient } from '@/api/entityClient';
import { useQuery, useQueryClient } from '@tanstack/react-query';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { Card, CardContent } from '@/components/ui/card';
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from '@/components/ui/select';
import { Skeleton } from '@/components/ui/skeleton';
import { ClipboardList, Columns3, List, Lock, Plus, Search } from 'lucide-react';
import { cn } from '@/lib/utils';
import TaskFormDialog from '@/components/tasks/TaskFormDialog';
import TaskRow from '@/components/tasks/TaskRow';
import TaskKanban from '@/components/tasks/TaskKanban';
import TaskTimeEntryDialog from '@/components/tasks/TaskTimeEntryDialog';
import { useAccessControl } from '@/hooks/useAccessControl';
import { TASK_PRIORITIES, applyTaskFilters, isTaskOverdue } from '@/lib/tasks';
import { toast } from 'sonner';

export default function Tarefas() {
    const queryClient = useQueryClient();
    const { currentUser, canAccessTasks, canCreateDocument, canDeleteProfessional } = useAccessControl();
    const [view, setView] = useState('kanban');
    const [filters, setFilters] = useState({ mine: false, assignedName: 'all', caseId: 'all', priority: 'all', overdueOnly: false, search: '' });
    const [formOpen, setFormOpen] = useState(false);
    const [editing, setEditing] = useState(null);
    const [timeTask, setTimeTask] = useState(null);

    const { data: tasks = [], isLoading } = useQuery({
        queryKey: ['team-tasks'],
        queryFn: () => apiClient.entities.CaseTask.list('-created_at', 500),
        enabled: canAccessTasks,
    });

    const invalidate = () => {
        queryClient.invalidateQueries({ queryKey: ['team-tasks'] });
        queryClient.invalidateQueries({ queryKey: ['case-tasks'] });
    };

    const people = useMemo(
        () => [...new Set(tasks.map(task => task.assigned_user_name).filter(Boolean))].sort(),
        [tasks]
    );
    const caseOptions = useMemo(() => {
        const map = new Map();
        tasks.forEach(task => { if (task.case_id) map.set(task.case_id, task.case_title || 'Processo'); });
        return [...map.entries()];
    }, [tasks]);

    const filtered = useMemo(() => applyTaskFilters(tasks, {
        ...filters,
        mine: filters.mine,
        userId: currentUser?.id,
        assignedName: filters.assignedName === 'all' ? '' : filters.assignedName,
        caseId: filters.caseId === 'all' ? '' : filters.caseId,
        priority: filters.priority === 'all' ? '' : filters.priority,
    }), [tasks, filters, currentUser?.id]);

    const overdueCount = tasks.filter(isTaskOverdue).length;
    const mineCount = tasks.filter(task => task.assigned_user_id === currentUser?.id && task.status !== 'concluida').length;

    const setFilter = (field, value) => setFilters(prev => ({ ...prev, [field]: value }));

    const updateTask = async (task, data) => {
        try {
            await apiClient.entities.CaseTask.update(task.id, data);
            invalidate();
        } catch (error) {
            toast.error('Sem permissão para atualizar esta tarefa');
        }
    };

    const toggleTask = (task) => {
        const completing = task.status !== 'concluida';
        updateTask(task, {
            status: completing ? 'concluida' : 'a_fazer',
            completed_at: completing ? new Date().toISOString() : null,
            completed_by_user_id: completing ? (currentUser?.id || '') : '',
        });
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

    if (!canAccessTasks) {
        return (
            <div className="py-24 text-center">
                <Lock className="h-10 w-10 text-muted-foreground/30 mx-auto mb-3" />
                <p className="font-heading text-lg font-semibold">Área restrita</p>
                <p className="text-sm text-muted-foreground mt-1">
                    Tarefas internas são acessíveis apenas aos perfis jurídicos do escritório.
                </p>
            </div>
        );
    }

    return (
        <div className="space-y-5">
            <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-3">
                <div>
                    <h1 className="font-heading text-2xl font-bold flex items-center gap-2">
                        <ClipboardList className="h-6 w-6 text-primary/70" /> Tarefas da Equipe
                    </h1>
                    <p className="text-sm text-muted-foreground">
                        {tasks.length} tarefas · {overdueCount} atrasadas · {mineCount} suas em aberto
                    </p>
                </div>
                <div className="flex items-center gap-2">
                    <div className="flex rounded-lg border p-0.5">
                        <Button variant={view === 'kanban' ? 'secondary' : 'ghost'} size="sm" className="h-7" onClick={() => setView('kanban')}>
                            <Columns3 className="h-3.5 w-3.5 mr-1.5" /> Kanban
                        </Button>
                        <Button variant={view === 'list' ? 'secondary' : 'ghost'} size="sm" className="h-7" onClick={() => setView('list')}>
                            <List className="h-3.5 w-3.5 mr-1.5" /> Lista
                        </Button>
                    </div>
                    {canCreateDocument && (
                        <Button size="sm" onClick={openNew}>
                            <Plus className="h-3.5 w-3.5 mr-1.5" /> Nova Tarefa
                        </Button>
                    )}
                </div>
            </div>

            <Card>
                <CardContent className="p-3 space-y-3">
                    <div className="flex flex-wrap items-center gap-2">
                        <Button
                            variant={filters.mine ? 'default' : 'outline'}
                            size="sm"
                            onClick={() => setFilter('mine', !filters.mine)}
                        >
                            Minhas Tarefas
                        </Button>
                        <Button
                            variant={filters.overdueOnly ? 'default' : 'outline'}
                            size="sm"
                            className={cn(!filters.overdueOnly && overdueCount > 0 && 'text-red-600 border-red-200')}
                            onClick={() => setFilter('overdueOnly', !filters.overdueOnly)}
                        >
                            Atrasadas ({overdueCount})
                        </Button>

                        <div className="relative flex-1 min-w-[180px]">
                            <Search className="h-3.5 w-3.5 absolute left-2.5 top-1/2 -translate-y-1/2 text-muted-foreground" />
                            <Input
                                value={filters.search}
                                onChange={e => setFilter('search', e.target.value)}
                                placeholder="Buscar tarefa, processo ou cliente..."
                                className="h-8 pl-8 text-sm"
                            />
                        </div>

                        <Select value={filters.assignedName} onValueChange={value => setFilter('assignedName', value)}>
                            <SelectTrigger className="h-8 w-[170px] text-sm"><SelectValue placeholder="Responsável" /></SelectTrigger>
                            <SelectContent>
                                <SelectItem value="all">Todos os responsáveis</SelectItem>
                                {people.map(name => <SelectItem key={name} value={name}>{name}</SelectItem>)}
                            </SelectContent>
                        </Select>

                        <Select value={filters.caseId} onValueChange={value => setFilter('caseId', value)}>
                            <SelectTrigger className="h-8 w-[190px] text-sm"><SelectValue placeholder="Processo" /></SelectTrigger>
                            <SelectContent>
                                <SelectItem value="all">Todos os processos</SelectItem>
                                {caseOptions.map(([id, title]) => <SelectItem key={id} value={id}>{title}</SelectItem>)}
                            </SelectContent>
                        </Select>

                        <Select value={filters.priority} onValueChange={value => setFilter('priority', value)}>
                            <SelectTrigger className="h-8 w-[150px] text-sm"><SelectValue placeholder="Prioridade" /></SelectTrigger>
                            <SelectContent>
                                <SelectItem value="all">Todas as prioridades</SelectItem>
                                {Object.entries(TASK_PRIORITIES).map(([value, meta]) => (
                                    <SelectItem key={value} value={value}>{meta.label}</SelectItem>
                                ))}
                            </SelectContent>
                        </Select>
                    </div>
                </CardContent>
            </Card>

            {isLoading ? (
                <div className="space-y-2">
                    <Skeleton className="h-20 rounded-xl" />
                    <Skeleton className="h-20 rounded-xl" />
                    <Skeleton className="h-20 rounded-xl" />
                </div>
            ) : filtered.length === 0 ? (
                <div className="py-20 text-center rounded-xl border bg-card">
                    <ClipboardList className="h-10 w-10 text-muted-foreground/25 mx-auto mb-2" />
                    <p className="text-sm text-muted-foreground">Nenhuma tarefa com esses filtros</p>
                    <p className="text-xs text-muted-foreground/70 mt-1">
                        Crie tarefas avulsas ou aplique um checklist dentro de um processo.
                    </p>
                </div>
            ) : view === 'kanban' ? (
                <TaskKanban
                    tasks={filtered}
                    onEdit={openEdit}
                    onMove={(task, status) => updateTask(task, {
                        status,
                        completed_at: status === 'concluida' ? (task.completed_at || new Date().toISOString()) : null,
                        completed_by_user_id: status === 'concluida' ? (currentUser?.id || '') : '',
                    })}
                />
            ) : (
                <div className="space-y-2">
                    {filtered.map(task => (
                        <TaskRow
                            key={task.id}
                            task={task}
                            onEdit={openEdit}
                            onDelete={removeTask}
                            onToggle={toggleTask}
                            onTimesheet={setTimeTask}
                            canDelete={canDeleteProfessional}
                            showCase
                        />
                    ))}
                </div>
            )}

            <TaskFormDialog open={formOpen} onOpenChange={setFormOpen} task={editing} />
            <TaskTimeEntryDialog open={!!timeTask} onOpenChange={(value) => !value && setTimeTask(null)} task={timeTask} />
        </div>
    );
}