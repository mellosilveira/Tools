import React, { useState } from 'react';
import { base44 } from '@/api/base44Client';
import { useQuery, useMutation, useQueryClient } from '@tanstack/react-query';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { Label } from '@/components/ui/label';
import { Textarea } from '@/components/ui/textarea';
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from '@/components/ui/select';
import { Loader2, Save, Plus } from 'lucide-react';
import ClientSelect from '@/components/documents/ClientSelect';
import CaseSelect from '@/components/documents/CaseSelect';
import { useAccessControl } from '@/hooks/useAccessControl';
import { AGREEMENT_STATUS, BILLING_MODELS, buildInstallments, formatBRL } from '@/lib/finance';
import { toast } from 'sonner';

const initial = (agreement = {}) => ({
  title: agreement.title || '',
  client_id: agreement.client_id || '',
  client_name: agreement.client_name || '',
  case_id: agreement.case_id || '',
  case_title: agreement.case_title || '',
  billing_model: agreement.billing_model || 'fixo_parcelado',
  total_value: agreement.total_value ?? '',
  success_fee_percent: agreement.success_fee_percent ?? '',
  hourly_rate: agreement.hourly_rate ?? '',
  installments_count: agreement.installments_count || 1,
  first_due_date: agreement.first_due_date || '',
  status: agreement.status || 'ativo',
  notes: agreement.notes || '',
});

export default function AgreementForm({ agreement, onDone, onCancel }) {
  const queryClient = useQueryClient();
  const { currentUser } = useAccessControl();
  const [form, setForm] = useState(() => initial(agreement));

  const { data: clients = [] } = useQuery({
    queryKey: ['clients'],
    queryFn: () => base44.entities.Client.list('name', 300),
  });

  const { data: cases = [] } = useQuery({
    queryKey: ['cases'],
    queryFn: () => base44.entities.LegalCase.list('-created_date', 300),
  });

  const setField = (field, value) => setForm(prev => ({ ...prev, [field]: value }));

  const preview = buildInstallments(form);
  const generatesInstallments = !agreement?.id && preview.length > 0;

  const saveMutation = useMutation({
    mutationFn: async () => {
      const payload = {
        company_id: currentUser?.company_id || '',
        title: form.title.trim(),
        client_id: form.client_id,
        client_name: form.client_name,
        case_id: form.case_id,
        case_title: form.case_title,
        billing_model: form.billing_model,
        total_value: Number(form.total_value) || 0,
        success_fee_percent: form.success_fee_percent === '' ? undefined : Number(form.success_fee_percent),
        hourly_rate: form.hourly_rate === '' ? undefined : Number(form.hourly_rate),
        installments_count: Number(form.installments_count) || 1,
        first_due_date: form.first_due_date,
        status: form.status,
        notes: form.notes,
        created_at: new Date().toISOString(),
      };

      if (agreement?.id) {
        await base44.entities.FeeAgreement.update(agreement.id, payload);
        return { updated: true };
      }

      const created = await base44.entities.FeeAgreement.create(payload);
      const installments = buildInstallments(payload);
      if (installments.length > 0) {
        await base44.entities.FinancialTransaction.bulkCreate(installments.map(installment => ({
          company_id: payload.company_id,
          client_id: payload.client_id,
          client_name: payload.client_name,
          case_id: payload.case_id,
          case_title: payload.case_title,
          fee_agreement_id: created.id,
          transaction_type: 'receita_honorario',
          category: payload.billing_model === 'partido_mensal' ? 'Partido Mensal' : 'Honorários Iniciais',
          description: `${payload.billing_model === 'partido_mensal' ? 'Partido mensal' : 'Parcela'} ${installment.label} — ${payload.title}`,
          amount: installment.amount,
          due_date: installment.due_date,
          status: 'pendente',
          is_reimbursable: false,
          created_by_user_id: currentUser?.id || '',
          created_by_name: currentUser?.full_name || '',
          created_at: new Date().toISOString(),
        })));
      }
      return { created: true, count: installments.length };
    },
    onSuccess: (result) => {
      queryClient.invalidateQueries({ queryKey: ['fee-agreements'] });
      queryClient.invalidateQueries({ queryKey: ['financial-transactions'] });
      toast.success(
        result.updated
          ? 'Contrato atualizado'
          : `Contrato criado${result.count ? ` com ${result.count} parcela${result.count !== 1 ? 's' : ''}` : ''}`
      );
      onDone?.();
    },
    onError: () => toast.error('Sem permissão para salvar este contrato'),
  });

  const handleSubmit = () => {
    if (!form.title.trim() || !form.client_id || !Number(form.total_value)) {
      toast.error('Informe título, cliente e valor do contrato');
      return;
    }
    saveMutation.mutate();
  };

  return (
    <div className="space-y-4">
      <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
        <div className="space-y-2 sm:col-span-2">
          <Label>Título do contrato</Label>
          <Input value={form.title} onChange={e => setField('title', e.target.value)} placeholder="Ex: Honorários iniciais — ação trabalhista" />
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
          <Label>Processo (opcional)</Label>
          <CaseSelect
            value={form.case_id}
            clientId={form.client_id}
            onChange={(caseId) => {
              const found = cases.find(item => item.id === caseId);
              setForm(prev => ({
                ...prev,
                case_id: caseId,
                case_title: found?.title || '',
                client_id: prev.client_id || found?.client_id || '',
                client_name: prev.client_name || found?.client_name || '',
              }));
            }}
          />
        </div>
        <div className="space-y-2">
          <Label>Modelo de cobrança</Label>
          <Select value={form.billing_model} onValueChange={v => setField('billing_model', v)}>
            <SelectTrigger><SelectValue /></SelectTrigger>
            <SelectContent>
              {Object.entries(BILLING_MODELS).map(([value, label]) => (
                <SelectItem key={value} value={value}>{label}</SelectItem>
              ))}
            </SelectContent>
          </Select>
        </div>
        <div className="space-y-2">
          <Label>{form.billing_model === 'partido_mensal' ? 'Valor mensal (R$)' : 'Valor total (R$)'}</Label>
          <Input type="number" step="0.01" value={form.total_value} onChange={e => setField('total_value', e.target.value)} />
        </div>
        <div className="space-y-2">
          <Label>Parcelas</Label>
          <Input
            type="number"
            min="1"
            value={form.installments_count}
            onChange={e => setField('installments_count', e.target.value)}
            disabled={form.billing_model === 'hora_timesheet' || form.billing_model === 'exito_quota_litis'}
          />
        </div>
        <div className="space-y-2">
          <Label>Primeiro vencimento</Label>
          <Input type="date" value={form.first_due_date} onChange={e => setField('first_due_date', e.target.value)} />
        </div>
        <div className="space-y-2">
          <Label>% de êxito</Label>
          <Input type="number" step="0.01" value={form.success_fee_percent} onChange={e => setField('success_fee_percent', e.target.value)} placeholder="Ex: 20" />
        </div>
        <div className="space-y-2">
          <Label>Valor/hora (R$)</Label>
          <Input type="number" step="0.01" value={form.hourly_rate} onChange={e => setField('hourly_rate', e.target.value)} />
        </div>
        <div className="space-y-2">
          <Label>Situação</Label>
          <Select value={form.status} onValueChange={v => setField('status', v)}>
            <SelectTrigger><SelectValue /></SelectTrigger>
            <SelectContent>
              {Object.entries(AGREEMENT_STATUS).map(([value, meta]) => (
                <SelectItem key={value} value={value}>{meta.label}</SelectItem>
              ))}
            </SelectContent>
          </Select>
        </div>
        <div className="space-y-2 sm:col-span-2">
          <Label>Observações</Label>
          <Textarea rows={2} value={form.notes} onChange={e => setField('notes', e.target.value)} />
        </div>
      </div>

      {generatesInstallments && (
        <div className="rounded-lg border bg-muted/30 p-3">
          <p className="text-xs font-medium mb-1">
            {preview.length} parcela{preview.length !== 1 ? 's' : ''} serão geradas automaticamente em Contas a Receber
          </p>
          <p className="text-[11px] text-muted-foreground">
            {preview.slice(0, 3).map(item => `${item.label}: ${formatBRL(item.amount)}`).join(' · ')}
            {preview.length > 3 ? ` · +${preview.length - 3}` : ''}
          </p>
        </div>
      )}

      <div className="flex justify-end gap-2">
        {onCancel && <Button variant="outline" onClick={onCancel} disabled={saveMutation.isPending}>Cancelar</Button>}
        <Button onClick={handleSubmit} disabled={saveMutation.isPending}>
          {saveMutation.isPending ? <Loader2 className="h-4 w-4 mr-2 animate-spin" /> : agreement?.id ? <Save className="h-4 w-4 mr-2" /> : <Plus className="h-4 w-4 mr-2" />}
          {agreement?.id ? 'Salvar contrato' : 'Criar contrato'}
        </Button>
      </div>
    </div>
  );
}
