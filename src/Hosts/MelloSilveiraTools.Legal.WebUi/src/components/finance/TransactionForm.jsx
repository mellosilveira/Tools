import React, { useEffect, useState } from 'react';
import { apiClient } from '@/api/entityClient';
import { useQuery, useMutation, useQueryClient } from '@tanstack/react-query';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { Label } from '@/components/ui/label';
import { Textarea } from '@/components/ui/textarea';
import { Switch } from '@/components/ui/switch';
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from '@/components/ui/select';
import { Loader2, Plus, Save } from 'lucide-react';
import ClientSelect from '@/components/documents/ClientSelect';
import CaseSelect from '@/components/documents/CaseSelect';
import { useAccessControl } from '@/hooks/useAccessControl';
import { format } from 'date-fns';
import {
  CATEGORIES, PAYMENT_METHODS, TRANSACTION_TYPES, TRANSACTION_STATUS,
} from '@/lib/finance';
import { toast } from 'sonner';

const emptyForm = (defaults = {}) => ({
  transaction_type: defaults.transaction_type || 'receita_honorario',
  category: defaults.category || 'Honorários Iniciais',
  description: defaults.description || '',
  amount: defaults.amount ?? '',
  due_date: defaults.due_date || format(new Date(), 'yyyy-MM-dd'),
  status: defaults.status || 'pendente',
  payment_method: defaults.payment_method || 'pix',
  is_reimbursable: defaults.is_reimbursable ?? false,
  client_id: defaults.client_id || '',
  client_name: defaults.client_name || '',
  case_id: defaults.case_id || '',
  case_title: defaults.case_title || '',
});

export default function TransactionForm({ transaction, defaults, lockType = false, onDone, onCancel }) {
  const queryClient = useQueryClient();
  const { currentUser } = useAccessControl();
  const [form, setForm] = useState(() => emptyForm(transaction || defaults));
  const [saving, setSaving] = useState(false);

  const { data: clients = [] } = useQuery({
    queryKey: ['clients'],
    queryFn: () => apiClient.entities.Client.list('name', 300),
  });

  const { data: cases = [] } = useQuery({
    queryKey: ['cases'],
    queryFn: () => apiClient.entities.LegalCase.list('-created_date', 300),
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
    }));
  }, [cases, form.case_id]);

  const setField = (field, value) => setForm(prev => ({ ...prev, [field]: value }));

  const handleClientChange = (clientId) => {
    const found = clients.find(item => item.id === clientId);
    setForm(prev => ({ ...prev, client_id: clientId, client_name: found?.name || '' }));
  };

  const handleCaseChange = (caseId) => {
    const found = cases.find(item => item.id === caseId);
    setForm(prev => ({
      ...prev,
      case_id: caseId,
      case_title: found?.title || '',
      client_id: prev.client_id || found?.client_id || '',
      client_name: prev.client_name || found?.client_name || '',
    }));
  };

  const handleSubmit = async () => {
    if (!form.description.trim() || !Number(form.amount)) {
      toast.error('Informe a descrição e o valor do lançamento');
      return;
    }
    setSaving(true);
    const payload = {
      company_id: currentUser?.company_id || '',
      transaction_type: form.transaction_type,
      category: form.category,
      description: form.description.trim(),
      amount: Number(form.amount),
      due_date: form.due_date,
      status: form.status,
      payment_method: form.payment_method,
      is_reimbursable: form.transaction_type === 'despesa_custa_processual' ? !!form.is_reimbursable : false,
      client_id: form.client_id,
      client_name: form.client_name,
      case_id: form.case_id,
      case_title: form.case_title,
      created_by_user_id: currentUser?.id || '',
      created_by_name: currentUser?.full_name || '',
      created_at: new Date().toISOString(),
      ...(form.status === 'pago' ? { paid_at: new Date().toISOString() } : {}),
    };

    try {
      if (transaction?.id) {
        await apiClient.entities.FinancialTransaction.update(transaction.id, payload);
      } else {
        await apiClient.entities.FinancialTransaction.create(payload);
      }
      queryClient.invalidateQueries({ queryKey: ['financial-transactions'] });
      toast.success(transaction?.id ? 'Lançamento atualizado' : 'Lançamento criado');
      onDone?.();
    } catch {
      toast.error('Sem permissão para salvar este lançamento');
    } finally {
      setSaving(false);
    }
  };

  return (
    <div className="space-y-4">
      <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
        {!lockType && (
          <div className="space-y-2">
            <Label>Tipo</Label>
            <Select value={form.transaction_type} onValueChange={v => setField('transaction_type', v)}>
              <SelectTrigger><SelectValue /></SelectTrigger>
              <SelectContent>
                {Object.entries(TRANSACTION_TYPES).map(([value, meta]) => (
                  <SelectItem key={value} value={value}>
                    {meta.kind === 'receita' ? 'Receita' : 'Despesa'} · {meta.label}
                  </SelectItem>
                ))}
              </SelectContent>
            </Select>
          </div>
        )}
        <div className="space-y-2">
          <Label>Categoria</Label>
          <Select value={form.category} onValueChange={v => setField('category', v)}>
            <SelectTrigger><SelectValue /></SelectTrigger>
            <SelectContent>
              {CATEGORIES.map(category => (
                <SelectItem key={category} value={category}>{category}</SelectItem>
              ))}
            </SelectContent>
          </Select>
        </div>
        <div className="space-y-2 sm:col-span-2">
          <Label>Descrição</Label>
          <Textarea
            rows={2}
            value={form.description}
            onChange={e => setField('description', e.target.value)}
            placeholder="Ex: Parcela 2/6 — honorários iniciais do caso X"
          />
        </div>
        <div className="space-y-2">
          <Label>Valor (R$)</Label>
          <Input type="number" step="0.01" value={form.amount} onChange={e => setField('amount', e.target.value)} placeholder="0,00" />
        </div>
        <div className="space-y-2">
          <Label>Vencimento</Label>
          <Input type="date" value={form.due_date} onChange={e => setField('due_date', e.target.value)} />
        </div>
        <div className="space-y-2">
          <Label>Situação</Label>
          <Select value={form.status} onValueChange={v => setField('status', v)}>
            <SelectTrigger><SelectValue /></SelectTrigger>
            <SelectContent>
              {Object.entries(TRANSACTION_STATUS).filter(([value]) => value !== 'atrasado').map(([value, meta]) => (
                <SelectItem key={value} value={value}>{meta.label}</SelectItem>
              ))}
            </SelectContent>
          </Select>
        </div>
        <div className="space-y-2">
          <Label>Forma de pagamento</Label>
          <Select value={form.payment_method} onValueChange={v => setField('payment_method', v)}>
            <SelectTrigger><SelectValue /></SelectTrigger>
            <SelectContent>
              {Object.entries(PAYMENT_METHODS).map(([value, label]) => (
                <SelectItem key={value} value={value}>{label}</SelectItem>
              ))}
            </SelectContent>
          </Select>
        </div>
        <div className="space-y-2">
          <Label>Cliente</Label>
          <ClientSelect value={form.client_id} onChange={handleClientChange} />
        </div>
        <div className="space-y-2">
          <Label>Processo / Caso</Label>
          <CaseSelect value={form.case_id} clientId={form.client_id} onChange={handleCaseChange} />
        </div>
        {form.transaction_type === 'despesa_custa_processual' && (
          <div className="sm:col-span-2 flex items-center justify-between rounded-lg border p-3">
            <div>
              <p className="text-sm font-medium">Custa reembolsável pelo cliente</p>
              <p className="text-[11px] text-muted-foreground">Permite gerar a cobrança de reembolso vinculada ao mesmo caso.</p>
            </div>
            <Switch checked={form.is_reimbursable} onCheckedChange={v => setField('is_reimbursable', v)} />
          </div>
        )}
      </div>

      <div className="flex justify-end gap-2 pt-1">
        {onCancel && <Button variant="outline" onClick={onCancel} disabled={saving}>Cancelar</Button>}
        <Button onClick={handleSubmit} disabled={saving}>
          {saving ? <Loader2 className="h-4 w-4 mr-2 animate-spin" /> : transaction?.id ? <Save className="h-4 w-4 mr-2" /> : <Plus className="h-4 w-4 mr-2" />}
          {transaction?.id ? 'Salvar lançamento' : 'Criar lançamento'}
        </Button>
      </div>
    </div>
  );
}
