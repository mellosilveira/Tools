import React, { useMemo, useState } from 'react';
import { apiClient } from '@/api/entityClient';
import { useQuery, useMutation, useQueryClient } from '@tanstack/react-query';
import { useAccessControl } from '@/hooks/useAccessControl';
import { Navigate } from 'react-router-dom';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from '@/components/ui/select';
import { Dialog, DialogContent, DialogHeader, DialogTitle } from '@/components/ui/dialog';
import { Skeleton } from '@/components/ui/skeleton';
import { Badge } from '@/components/ui/badge';
import DeadlineCard from '@/components/deadlines/DeadlineCard';
import DeadlineForm from '@/components/deadlines/DeadlineForm';
import DeadlineCalendar from '@/components/deadlines/DeadlineCalendar';
import DeadlineKanban from '@/components/deadlines/DeadlineKanban';
import DeadlineCompleteDialog from '@/components/deadlines/DeadlineCompleteDialog';
import HolidayManager from '@/components/deadlines/HolidayManager';
import { CalendarClock, List, CalendarDays, Columns3, Plus, Search, Shield } from 'lucide-react';
import { cn } from '@/lib/utils';
import { toast } from 'sonner';
import {
  DEADLINE_STATUS, DEADLINE_TYPES, differenceInCalendarDaysSafe,
  getUrgency, isOpenDeadline,
} from '@/lib/deadlineCalculator';

const VIEWS = [
  { key: 'lista', label: 'Lista', icon: List },
  { key: 'calendario', label: 'Calendário', icon: CalendarDays },
  { key: 'kanban', label: 'Kanban', icon: Columns3 },
];

export default function Deadlines() {
  const queryClient = useQueryClient();
  const { canAccess, canCreateDocument, canAccessProfessional, isLoading: loadingAccess } = useAccessControl();

  const [view, setView] = useState('lista');
  const [search, setSearch] = useState('');
  const [statusFilter, setStatusFilter] = useState('abertos');
  const [typeFilter, setTypeFilter] = useState('all');
  const [responsibleFilter, setResponsibleFilter] = useState('all');
  const [areaFilter, setAreaFilter] = useState('all');
  const [periodFilter, setPeriodFilter] = useState('all');

  const [formOpen, setFormOpen] = useState(false);
  const [editing, setEditing] = useState(null);
  const [completing, setCompleting] = useState(null);
  const [holidaysOpen, setHolidaysOpen] = useState(false);

  const { data: deadlines = [], isLoading } = useQuery({
    queryKey: ['deadlines'],
    queryFn: () => apiClient.entities.LegalDeadline.list('fatal_due_date', 300),
  });

  const invalidate = () => queryClient.invalidateQueries({ queryKey: ['deadlines'] });

  const createMutation = useMutation({
    mutationFn: (data) => apiClient.entities.LegalDeadline.create(data),
    onSuccess: () => { invalidate(); toast.success('Prazo criado'); setFormOpen(false); },
    onError: () => toast.error('Não foi possível criar o prazo'),
  });

  const updateMutation = useMutation({
    mutationFn: ({ id, data }) => apiClient.entities.LegalDeadline.update(id, data),
    onSuccess: () => { invalidate(); toast.success('Prazo atualizado'); setEditing(null); },
    onError: () => toast.error('Não foi possível atualizar o prazo'),
  });

  const statusMutation = useMutation({
    mutationFn: ({ id, status }) => apiClient.entities.LegalDeadline.update(id, { status }),
    onSuccess: () => { invalidate(); toast.success('Status atualizado'); },
    onError: () => toast.error('Não foi possível mover o prazo'),
  });

  const visible = useMemo(
    () => deadlines.filter(deadline => canAccess(deadline.confidentiality_level)),
    [deadlines, canAccess]
  );

  const responsibles = useMemo(
    () => [...new Set(visible.map(d => d.responsible_name).filter(Boolean))],
    [visible]
  );
  const areas = useMemo(
    () => [...new Set(visible.map(d => d.practice_area).filter(Boolean))],
    [visible]
  );

  const filtered = useMemo(() => visible.filter((deadline) => {
    const urgency = getUrgency(deadline);

    if (statusFilter === 'abertos' && !isOpenDeadline(deadline)) return false;
    if (!['abertos', 'all'].includes(statusFilter) && deadline.status !== statusFilter) return false;
    if (typeFilter !== 'all' && deadline.deadline_type !== typeFilter) return false;
    if (responsibleFilter !== 'all' && deadline.responsible_name !== responsibleFilter) return false;
    if (areaFilter !== 'all' && deadline.practice_area !== areaFilter) return false;

    if (periodFilter === 'atrasados' && urgency !== 'atrasado') return false;
    if (periodFilter === 'hoje' && urgency !== 'hoje') return false;
    if (periodFilter === '3dias' && !['hoje', 'tres_dias'].includes(urgency)) return false;
    if (periodFilter === 'semana' && !['hoje', 'tres_dias', 'semana'].includes(urgency)) return false;
    if (periodFilter === 'mes') {
      const days = differenceInCalendarDaysSafe(deadline.fatal_due_date);
      if (days === null || days < 0 || days > 30) return false;
    }

    if (search) {
      const query = search.toLowerCase();
      const haystack = [deadline.title, deadline.client_name, deadline.case_title, deadline.description]
        .filter(Boolean).join(' ').toLowerCase();
      if (!haystack.includes(query)) return false;
    }
    return true;
  }).sort((a, b) => new Date(a.fatal_due_date) - new Date(b.fatal_due_date)), [
    visible, statusFilter, typeFilter, responsibleFilter, areaFilter, periodFilter, search,
  ]);

  if (loadingAccess) return null;
  if (!canAccessProfessional) return <Navigate to="/training" replace />;

  const counters = {
    atrasados: visible.filter(d => getUrgency(d) === 'atrasado').length,
    hoje: visible.filter(d => getUrgency(d) === 'hoje').length,
    proximos: visible.filter(d => getUrgency(d) === 'tres_dias').length,
  };

  return (
    <div className="space-y-6">
      <div className="flex flex-col sm:flex-row sm:items-end justify-between gap-4">
        <div>
          <h1 className="font-heading text-2xl md:text-3xl font-bold flex items-center gap-2">
            <CalendarClock className="h-6 w-6 text-primary" /> Prazos e Audiências
          </h1>
          <p className="text-sm text-muted-foreground mt-1">
            Controladoria jurídica com contagem assistida, dupla checagem e registro de cumprimento
          </p>
        </div>
        <div className="flex flex-wrap gap-2">
          <Button variant="outline" onClick={() => setHolidaysOpen(true)}>
            <CalendarDays className="h-4 w-4 mr-2" /> Feriados
          </Button>
          {canCreateDocument && (
            <Button onClick={() => setFormOpen(true)}>
              <Plus className="h-4 w-4 mr-2" /> Novo Prazo
            </Button>
          )}
        </div>
      </div>

      <div className="flex flex-wrap gap-2">
        {[
          { label: 'Atrasados', value: counters.atrasados, className: 'bg-red-50 text-red-700 border-red-200' },
          { label: 'Vencem hoje', value: counters.hoje, className: 'bg-amber-50 text-amber-700 border-amber-200' },
          { label: 'Próximos 3 dias', value: counters.proximos, className: 'bg-orange-50 text-orange-700 border-orange-200' },
        ].map(item => (
          <Badge key={item.label} variant="outline" className={cn('text-[11px] border px-2.5 py-1', item.className)}>
            {item.label}: {item.value}
          </Badge>
        ))}
        <span className="text-[11px] text-muted-foreground flex items-center gap-1.5 ml-auto">
          <Shield className="h-3.5 w-3.5 text-primary/60" /> Prazos respeitam o nível de confidencialidade do processo
        </span>
      </div>

      <div className="flex flex-wrap items-center gap-2">
        <div className="relative flex-1 min-w-52">
          <Search className="absolute left-3 top-1/2 -translate-y-1/2 h-4 w-4 text-muted-foreground" />
          <Input
            className="pl-9"
            placeholder="Buscar por prazo, cliente ou processo..."
            value={search}
            onChange={e => setSearch(e.target.value)}
          />
        </div>
        <Select value={statusFilter} onValueChange={setStatusFilter}>
          <SelectTrigger className="w-44"><SelectValue placeholder="Status" /></SelectTrigger>
          <SelectContent>
            <SelectItem value="abertos">Em aberto</SelectItem>
            <SelectItem value="all">Todos os status</SelectItem>
            {Object.entries(DEADLINE_STATUS).map(([value, config]) => (
              <SelectItem key={value} value={value}>{config.label}</SelectItem>
            ))}
          </SelectContent>
        </Select>
        <Select value={typeFilter} onValueChange={setTypeFilter}>
          <SelectTrigger className="w-40"><SelectValue placeholder="Tipo" /></SelectTrigger>
          <SelectContent>
            <SelectItem value="all">Todos os tipos</SelectItem>
            {Object.entries(DEADLINE_TYPES).map(([value, label]) => (
              <SelectItem key={value} value={value}>{label}</SelectItem>
            ))}
          </SelectContent>
        </Select>
        <Select value={periodFilter} onValueChange={setPeriodFilter}>
          <SelectTrigger className="w-40"><SelectValue placeholder="Período" /></SelectTrigger>
          <SelectContent>
            <SelectItem value="all">Qualquer data</SelectItem>
            <SelectItem value="atrasados">Atrasados</SelectItem>
            <SelectItem value="hoje">Hoje</SelectItem>
            <SelectItem value="3dias">Próximos 3 dias</SelectItem>
            <SelectItem value="semana">Esta semana</SelectItem>
            <SelectItem value="mes">Próximos 30 dias</SelectItem>
          </SelectContent>
        </Select>
        {responsibles.length > 0 && (
          <Select value={responsibleFilter} onValueChange={setResponsibleFilter}>
            <SelectTrigger className="w-40"><SelectValue placeholder="Responsável" /></SelectTrigger>
            <SelectContent>
              <SelectItem value="all">Todos os responsáveis</SelectItem>
              {responsibles.map(name => <SelectItem key={name} value={name}>{name}</SelectItem>)}
            </SelectContent>
          </Select>
        )}
        {areas.length > 0 && (
          <Select value={areaFilter} onValueChange={setAreaFilter}>
            <SelectTrigger className="w-40"><SelectValue placeholder="Área" /></SelectTrigger>
            <SelectContent>
              <SelectItem value="all">Todas as áreas</SelectItem>
              {areas.map(area => <SelectItem key={area} value={area}>{area}</SelectItem>)}
            </SelectContent>
          </Select>
        )}
      </div>

      <div className="inline-flex items-center gap-1 rounded-lg bg-muted p-1">
        {VIEWS.map(({ key, label, icon: Icon }) => (
          <button
            key={key}
            onClick={() => setView(key)}
            className={cn(
              'flex items-center gap-1.5 px-3 py-1.5 rounded-md text-xs font-medium transition-colors',
              view === key ? 'bg-background shadow-sm text-foreground' : 'text-muted-foreground hover:text-foreground'
            )}
          >
            <Icon className="h-3.5 w-3.5" /> {label}
          </button>
        ))}
      </div>

      {isLoading ? (
        <div className="space-y-3">
          {[...Array(4)].map((_, i) => <Skeleton key={i} className="h-24 rounded-xl" />)}
        </div>
      ) : filtered.length === 0 ? (
        <div className="py-20 text-center bg-card rounded-xl border">
          <CalendarClock className="h-12 w-12 text-muted-foreground/20 mx-auto mb-3" />
          <p className="text-sm font-medium text-muted-foreground">Nenhum prazo encontrado</p>
          <p className="text-xs text-muted-foreground/70 mt-1">Ajuste os filtros ou cadastre um novo prazo.</p>
        </div>
      ) : view === 'lista' ? (
        <div className="space-y-3">
          {filtered.map(deadline => (
            <DeadlineCard
              key={deadline.id}
              deadline={deadline}
              onClick={setEditing}
              onComplete={setCompleting}
            />
          ))}
        </div>
      ) : view === 'calendario' ? (
        <DeadlineCalendar deadlines={filtered} onSelect={setEditing} />
      ) : (
        <DeadlineKanban
          deadlines={filtered}
          onSelect={setEditing}
          onStatusChange={(deadline, status) => statusMutation.mutate({ id: deadline.id, status })}
        />
      )}

      <Dialog open={formOpen} onOpenChange={setFormOpen}>
        <DialogContent className="max-w-3xl max-h-[90vh] overflow-y-auto">
          <DialogHeader><DialogTitle className="font-heading">Novo Prazo / Audiência</DialogTitle></DialogHeader>
          <DeadlineForm
            onSubmit={(data) => createMutation.mutate(data)}
            onCancel={() => setFormOpen(false)}
            isSubmitting={createMutation.isPending}
          />
        </DialogContent>
      </Dialog>

      <Dialog open={!!editing} onOpenChange={(open) => { if (!open) setEditing(null); }}>
        <DialogContent className="max-w-3xl max-h-[90vh] overflow-y-auto">
          <DialogHeader><DialogTitle className="font-heading">Editar Prazo / Audiência</DialogTitle></DialogHeader>
          {editing && (
            <DeadlineForm
              key={editing.id}
              deadline={editing}
              onSubmit={(data) => updateMutation.mutate({ id: editing.id, data })}
              onCancel={() => setEditing(null)}
              isSubmitting={updateMutation.isPending}
            />
          )}
        </DialogContent>
      </Dialog>

      <DeadlineCompleteDialog
        deadline={completing}
        open={!!completing}
        onClose={() => setCompleting(null)}
      />

      <HolidayManager open={holidaysOpen} onOpenChange={setHolidaysOpen} />
    </div>
  );
}
