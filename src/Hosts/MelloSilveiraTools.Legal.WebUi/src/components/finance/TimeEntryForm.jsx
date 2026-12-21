import React, { useState } from 'react';
import { apiClient } from '@/api/entityClient';
import { useQuery, useMutation, useQueryClient } from '@tanstack/react-query';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { Label } from '@/components/ui/label';
import { Textarea } from '@/components/ui/textarea';
import { Switch } from '@/components/ui/switch';
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from '@/components/ui/select';
import { Loader2, Save, Plus } from 'lucide-react';
import CaseSelect from '@/components/documents/CaseSelect';
import { useAccessControl } from '@/hooks/useAccessControl';
import { BILLING_STATUS, entryAmount, formatBRL } from '@/lib/finance';
import { format } from 'date-fns';
import { toast } from 'sonner';

const initial = (entry = {}, defaults = {}) => ({
  case_id: entry.case_id || defaults.case_id || '',
  case_title: entry.case_title || defaults.case_title || '',
  client_id: entry.client_id || defaults.client_id || '',
  client_name: entry.client_name || defaults.client_name || '',
  entry_date: entry.entry_date || format(new Date(), 'yyyy-MM-dd'),
  duration_minutes: entry.duration_minutes ?? defaults.duration_minutes ?? 60,
  description: entry.description || defaults.description || '',
  is_billable: entry.is_billable ?? true,
  hourly_rate: entry.hourly_rate ?? defaults.hourly_rate ?? '',
  billing_status: entry.billing_status || 'nao_faturado',
});

export default function TimeEntryForm({ entry, defaults, onDone, onCancel }) {
  const queryClient = useQueryClient();
  const { currentUser } = useAccessControl();
  const [form, setForm] = useState(() => initial(entry, defaults));

  const { data: cases = [] } = useQuery({
    queryKey: ['cases'],
    queryFn: () => apiClient.entities.LegalCase.list('-created_date', 300),
  });

  const { data: agreements = [] } = useQuery({
    queryKey: ['fee-agreements'],
    queryFn: () => apiClient.entities.FeeAgreement.list('-created_date', 200),
  });

  const setField = (field, value) => setForm(prev => ({ ...prev, [field]: value }));

  const handleCaseChange = (caseId) => {
    const found = cases.find(item => item.id === caseId);
    const agreement = agreements.find(item => item.case_id === caseId && item.hourly_rate);
    setForm(prev => ({
      ...prev,
      case_id: caseId,
      case_title: found?.title || '',
      client_id: found?.client_id || prev.client_id,
      client_name: found?.client_name || prev.client_name,
      hourly_rate: prev.hourly_rate || agreement?.hourly_rate || '',
    }));
  };

  const amount = entryAmount({
    duration_minutes: Number(form.duration_minutes) || 0,
    hourly_rate: Number(form.hourly_rate) || 0,
  });

  const saveMutation = useMutation({
    mutationFn: async () => {
      const isBillable = !!form.is_billable;
      const payload = {
        company_id: currentUser?.company_id || '',
        case_id: form.case_id,
        case_title: form.case_title,
        client_id: form.client_id,
        client_name: form.client_name,
        user_id: entry?.user_id || currentUser?.id || '',
        user_name: entry?.user_name || currentUser?.full_name || '',
        entry_date: form.entry_date,
        duration_minutes: Number(form.duration_minutes) || 0,
        description: form.description.trim(),
        is_billable: isBillable,
        hourly_rate: Number(form.hourly_rate) || 0,
        calculated_amount: amount,
        billing_status: isBillable ? form.billing_status : 'nao_cobravel',
        created_at: entry?.created_at || new Date().toISOString(),
      };

      if (entry?.id) {
        await apiClient.entities.TimeEntry.update(entry.id, payload);
      } else {
        await apiClient.entities.TimeEntry.create(payload);
      }
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['time-entries'] });
      toast.success(entry?.id ? 'Apontamento atualizado' : 'Horas apontadas');
      onDone?.();
    },
    onError: () => toast.error('Sem permissão para salvar este apontamento'),
  });

  const handleSubmit = () => {
    if (!form.case_id || !Number(form.duration_minutes)) {
      toast.error('Informe o processo e a duração');
      return;
    }
    saveMutation.mutate();
  };

  return (
    <div className="space-y-4">
      <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
        <div className="space-y-2 sm:col-span-2">
          <Label>Processo / Caso</Label>
          <CaseSelect value={form.case_id} onChange={handleCaseChange} />
        </div>
        <div className="space-y-2">
          <Label>Data</Label>
          <Input type="date" value={form.entry_date} onChange={e => setField('entry_date', e.target.value)} />
        </div>
        <div className="space-y-2">
          <Label>Duração (minutos)</Label>
          <Input type="number" min="1" value={form.duration_minutes} onChange={e => setField('duration_minutes', e.target.value)} />
        </div>
        <div className="space-y-2">
          <Label>Valor/hora (R$)</Label>
          <Input type="number" step="0.01" value={form.hourly_rate} onChange={e => setField('hourly_rate', e.target.value)} />
        </div>
        <div className="space-y-2">
          <Label>Situação de faturamento</Label>
          <Select value={form.billing_status} onValueChange={v => setField('billing_status', v)} disabled={!form.is_billable}>
            <SelectTrigger><SelectValue /></SelectTrigger>
            <SelectContent>
              {Object.entries(BILLING_STATUS).map(([value, meta]) => (
                <SelectItem key={value} value={value}>{meta.label}</SelectItem>
              ))}
            </SelectContent>
          </Select>
        </div>
        <div className="space-y-2 sm:col-span-2">
          <Label>Descrição do trabalho</Label>
          <Textarea rows={2} value={form.description} onChange={e => setField('description', e.target.value)} placeholder="Ex: Elaboração de contestação e reunião com cliente" />
        </div>
        <div className="sm:col-span-2 flex items-center justify-between rounded-lg border p-3">
          <div>
            <p className="text-sm font-medium">Horas faturáveis</p>
            <p className="text-[11px] text-muted-foreground">Valor calculado: {formatBRL(amount)}</p>
          </div>
          <Switch checked={form.is_billable} onCheckedChange={v => setField('is_billable', v)} />
        </div>
      </div>

      <div className="flex justify-end gap-2">
        {onCancel && <Button variant="outline" onClick={onCancel} disabled={saveMutation.isPending}>Cancelar</Button>}
        <Button onClick={handleSubmit} disabled={saveMutation.isPending}>
          {saveMutation.isPending ? <Loader2 className="h-4 w-4 mr-2 animate-spin" /> : entry?.id ? <Save className="h-4 w-4 mr-2" /> : <Plus className="h-4 w-4 mr-2" />}
          {entry?.id ? 'Salvar apontamento' : 'Apontar horas'}
        </Button>
      </div>
    </div>
  );
}
