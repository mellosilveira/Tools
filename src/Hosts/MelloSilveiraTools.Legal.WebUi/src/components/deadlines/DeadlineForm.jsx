import React, { useEffect, useMemo, useState } from 'react';
import { apiClient } from '@/api/entityClient';
import { useQuery } from '@tanstack/react-query';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { Label } from '@/components/ui/label';
import { Textarea } from '@/components/ui/textarea';
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from '@/components/ui/select';
import { Switch } from '@/components/ui/switch';
import { Loader2, Calculator, ShieldAlert } from 'lucide-react';
import ClientSelect from '@/components/documents/ClientSelect';
import CaseSelect from '@/components/documents/CaseSelect';
import UserSelect from '@/components/common/UserSelect';
import { useAccessControl } from '@/hooks/useAccessControl';
import { CONFIDENTIALITY_LABELS } from '@/lib/legalLabels';
import {
  COUNTING_RULES, DEADLINE_PRIORITY, DEADLINE_STATUS, DEADLINE_TYPES,
  computeFatalDate, formatDeadlineDate, suggestInternalDate,
} from '@/lib/deadlineCalculator';

const buildInitial = (deadline, defaults) => ({
  title: deadline?.title || defaults?.title || '',
  description: deadline?.description || defaults?.description || '',
  deadline_type: deadline?.deadline_type || 'prazo_fatal',
  counting_rule: deadline?.counting_rule || defaults?.countingRule || 'dias_uteis_cpc',
  publication_date: deadline?.publication_date
    ? String(deadline.publication_date).slice(0, 10)
    : (defaults?.publicationDate || ''),
  days_count: deadline?.days_count ?? defaults?.daysCount ?? '',
  internal_due_date: deadline?.internal_due_date ? String(deadline.internal_due_date).slice(0, 16) : '',
  fatal_due_date: deadline?.fatal_due_date ? String(deadline.fatal_due_date).slice(0, 16) : '',
  priority: deadline?.priority || 'media',
  status: deadline?.status || 'pendente',
  confidentiality_level: deadline?.confidentiality_level || 'interno',
  case_id: deadline?.case_id || defaults?.caseId || '',
  case_title: deadline?.case_title || defaults?.caseTitle || '',
  client_id: deadline?.client_id || defaults?.clientId || '',
  client_name: deadline?.client_name || defaults?.clientName || '',
  practice_area: deadline?.practice_area || '',
  responsible_user_id: deadline?.responsible_user_id || '',
  responsible_name: deadline?.responsible_name || '',
  reviewer_user_id: deadline?.reviewer_user_id || '',
  reviewer_name: deadline?.reviewer_name || '',
  location_or_link: deadline?.location_or_link || '',
  visible_to_client: deadline?.visible_to_client || false,
});

export default function DeadlineForm({ deadline, defaults, onSubmit, onCancel, isSubmitting }) {
  const { currentUser } = useAccessControl();
  const [form, setForm] = useState(() => buildInitial(deadline, defaults));

  const { data: cases = [] } = useQuery({
    queryKey: ['cases'],
    queryFn: () => apiClient.entities.LegalCase.list('-created_date', 300),
  });

  const { data: clients = [] } = useQuery({
    queryKey: ['clients'],
    queryFn: () => apiClient.entities.Client.list('name', 300),
  });

  useEffect(() => {
    if (!form.case_id) return;
    const found = cases.find(item => item.id === form.case_id);
    if (!found) return;
    setForm(prev => ({
      ...prev,
      case_title: prev.case_title || found.title || '',
      client_id: prev.client_id || found.client_id || '',
      client_name: prev.client_name || found.client_name || '',
      practice_area: prev.practice_area || found.practice_area || '',
      confidentiality_level: deadline ? prev.confidentiality_level : (found.confidentiality_level || prev.confidentiality_level),
    }));
  }, [cases, form.case_id, deadline]);

  const { data: holidays = [] } = useQuery({
    queryKey: ['court-holidays'],
    queryFn: () => apiClient.entities.CourtHoliday.list('date', 400),
  });

  const setField = (key, value) => setForm(prev => ({ ...prev, [key]: value }));

  const handleCaseChange = (caseId) => {
    const found = cases.find(item => item.id === caseId);
    setForm(prev => ({
      ...prev,
      case_id: caseId,
      case_title: found?.title || '',
      client_id: found?.client_id || prev.client_id,
      client_name: found?.client_name || prev.client_name,
      practice_area: found?.practice_area || prev.practice_area,
      confidentiality_level: found?.confidentiality_level || prev.confidentiality_level,
    }));
  };

  const computedFatal = useMemo(() => computeFatalDate({
    publicationDate: form.publication_date,
    daysCount: form.days_count,
    countingRule: form.counting_rule,
    holidays,
  }), [form.publication_date, form.days_count, form.counting_rule, holidays]);

  const suggestedInternal = useMemo(() => suggestInternalDate(computedFatal, holidays), [computedFatal, holidays]);

  useEffect(() => {
    if (!computedFatal) return;
    setForm(prev => ({
      ...prev,
      fatal_due_date: `${computedFatal}T23:59`,
      internal_due_date: suggestedInternal ? `${suggestedInternal}T18:00` : prev.internal_due_date,
    }));
  }, [computedFatal, suggestedInternal]);

  const handleSubmit = (event) => {
    event.preventDefault();
    if (!form.title.trim()) return;
    if (!form.fatal_due_date) return;
    onSubmit({
      ...form,
      title: form.title.trim(),
      days_count: form.days_count === '' ? null : Number(form.days_count),
      publication_date: form.publication_date || null,
      internal_due_date: form.internal_due_date || null,
      company_id: currentUser?.company_id || '',
    });
  };

  return (
    <form onSubmit={handleSubmit} className="space-y-5">
      <div className="space-y-2">
        <Label>Título *</Label>
        <Input value={form.title} onChange={e => setField('title', e.target.value)} placeholder="Ex: Contestação — prazo fatal" required />
      </div>

      <div className="grid grid-cols-1 sm:grid-cols-2 gap-4">
        <div className="space-y-2">
          <Label>Vínculo com processo</Label>
          <CaseSelect value={form.case_id} onChange={handleCaseChange} clientId={form.client_id || undefined} />
        </div>
        <div className="space-y-2">
          <Label>Cliente</Label>
          <ClientSelect
            value={form.client_id}
            onChange={(clientId) => {
              const found = clients.find(item => item.id === clientId);
              setForm(prev => ({ ...prev, client_id: clientId, client_name: found?.name || '' }));
            }}
          />
        </div>
        <div className="space-y-2">
          <Label>Tipo</Label>
          <Select value={form.deadline_type} onValueChange={v => setField('deadline_type', v)}>
            <SelectTrigger><SelectValue /></SelectTrigger>
            <SelectContent>
              {Object.entries(DEADLINE_TYPES).map(([value, label]) => (
                <SelectItem key={value} value={value}>{label}</SelectItem>
              ))}
            </SelectContent>
          </Select>
        </div>
        <div className="space-y-2">
          <Label>Prioridade</Label>
          <Select value={form.priority} onValueChange={v => setField('priority', v)}>
            <SelectTrigger><SelectValue /></SelectTrigger>
            <SelectContent>
              {Object.entries(DEADLINE_PRIORITY).map(([value, config]) => (
                <SelectItem key={value} value={value}>{config.label}</SelectItem>
              ))}
            </SelectContent>
          </Select>
        </div>
      </div>

      <div className="rounded-xl border bg-muted/30 p-4 space-y-4">
        <div className="flex items-center gap-2 text-sm font-medium">
          <Calculator className="h-4 w-4 text-primary/70" /> Contagem do prazo
        </div>
        <div className="grid grid-cols-1 sm:grid-cols-3 gap-4">
          <div className="space-y-2">
            <Label>Publicação / intimação</Label>
            <Input type="date" value={form.publication_date} onChange={e => setField('publication_date', e.target.value)} />
          </div>
          <div className="space-y-2">
            <Label>Dias</Label>
            <Input type="number" min="1" value={form.days_count} onChange={e => setField('days_count', e.target.value)} placeholder="Ex: 15" />
          </div>
          <div className="space-y-2">
            <Label>Regra</Label>
            <Select value={form.counting_rule} onValueChange={v => setField('counting_rule', v)}>
              <SelectTrigger><SelectValue /></SelectTrigger>
              <SelectContent>
                {Object.entries(COUNTING_RULES).map(([value, label]) => (
                  <SelectItem key={value} value={value}>{label}</SelectItem>
                ))}
              </SelectContent>
            </Select>
          </div>
        </div>

        {computedFatal && (
          <p className="text-xs text-foreground/80">
            Prazo calculado: <span className="font-semibold">{formatDeadlineDate(computedFatal, false)}</span>
            {suggestedInternal && <span className="text-muted-foreground"> · prazo interno sugerido: {formatDeadlineDate(suggestedInternal, false)}</span>}
          </p>
        )}

        <div className="grid grid-cols-1 sm:grid-cols-2 gap-4">
          <div className="space-y-2">
            <Label>Prazo interno da equipe</Label>
            <Input type="datetime-local" value={form.internal_due_date} onChange={e => setField('internal_due_date', e.target.value)} />
          </div>
          <div className="space-y-2">
            <Label>Prazo fatal / audiência *</Label>
            <Input type="datetime-local" value={form.fatal_due_date} onChange={e => setField('fatal_due_date', e.target.value)} required />
          </div>
        </div>

        <div className="flex gap-2 rounded-lg border border-amber-200 bg-amber-50 p-3">
          <ShieldAlert className="h-4 w-4 text-amber-600 mt-0.5 flex-shrink-0" />
          <p className="text-[11px] leading-relaxed text-amber-800">
            Cálculo assistido para apoio operacional — confirme sempre feriados municipais e portarias locais do tribunal.
          </p>
        </div>
      </div>

      <div className="grid grid-cols-1 sm:grid-cols-2 gap-4">
        <div className="space-y-2">
          <Label>Responsável (advogado executor)</Label>
          <UserSelect
            value={form.responsible_user_id}
            onChange={(value, user) => setForm(prev => ({
              ...prev,
              responsible_user_id: user ? value : '',
              responsible_name: user ? (user.full_name || user.email) : value,
            }))}
          />
        </div>
        <div className="space-y-2">
          <Label>Revisor (controladoria)</Label>
          <UserSelect
            value={form.reviewer_user_id}
            onChange={(value, user) => setForm(prev => ({
              ...prev,
              reviewer_user_id: user ? value : '',
              reviewer_name: user ? (user.full_name || user.email) : value,
            }))}
            placeholder="Selecione o revisor"
          />
        </div>
        <div className="space-y-2">
          <Label>Status</Label>
          <Select value={form.status} onValueChange={v => setField('status', v)}>
            <SelectTrigger><SelectValue /></SelectTrigger>
            <SelectContent>
              {Object.entries(DEADLINE_STATUS).map(([value, config]) => (
                <SelectItem key={value} value={value}>{config.label}</SelectItem>
              ))}
            </SelectContent>
          </Select>
        </div>
        <div className="space-y-2">
          <Label>Confidencialidade</Label>
          <Select value={form.confidentiality_level} onValueChange={v => setField('confidentiality_level', v)}>
            <SelectTrigger><SelectValue /></SelectTrigger>
            <SelectContent>
              {Object.entries(CONFIDENTIALITY_LABELS).map(([value, label]) => (
                <SelectItem key={value} value={value}>{label}</SelectItem>
              ))}
            </SelectContent>
          </Select>
        </div>
      </div>

      <div className="space-y-2">
        <Label>Local ou link (audiência / vara)</Label>
        <Input value={form.location_or_link} onChange={e => setField('location_or_link', e.target.value)} placeholder="Endereço do fórum ou link da videoconferência" />
      </div>

      <div className="space-y-2">
        <Label>Detalhes</Label>
        <Textarea rows={3} value={form.description} onChange={e => setField('description', e.target.value)} placeholder="Instruções, exigências e observações do prazo" />
      </div>

      {['audiencia', 'pericia', 'diligencia'].includes(form.deadline_type) && (
        <div className="flex items-center justify-between gap-3 rounded-lg border p-3">
          <div>
            <p className="text-sm font-medium">Compartilhar no Portal do Cliente</p>
            <p className="text-[11px] text-muted-foreground">
              Audiências, perícias e diligências liberadas aparecem nos próximos compromissos do cliente.
            </p>
          </div>
          <Switch
            checked={form.visible_to_client}
            onCheckedChange={value => setField('visible_to_client', value)}
          />
        </div>
      )}

      <div className="flex justify-end gap-2 pt-2">
        <Button type="button" variant="outline" onClick={onCancel}>Cancelar</Button>
        <Button type="submit" disabled={isSubmitting}>
          {isSubmitting && <Loader2 className="h-4 w-4 mr-2 animate-spin" />}
          {deadline ? 'Salvar prazo' : 'Criar prazo'}
        </Button>
      </div>
    </form>
  );
}
