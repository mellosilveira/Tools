import React, { useState } from 'react';
import { apiClient } from '@/api/entityClient';
import { useQuery } from '@tanstack/react-query';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { Label } from '@/components/ui/label';
import { Textarea } from '@/components/ui/textarea';
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from '@/components/ui/select';
import { Loader2, Database } from 'lucide-react';
import { toast } from 'sonner';
import SearchableSelect from '@/components/common/SearchableSelect';
import { useAccessControl } from '@/hooks/useAccessControl';
import { PRACTICE_AREAS } from '@/lib/legalLabels';
import { LEAD_ORIGINS, LEAD_STAGES } from '@/lib/crm';

export default function LeadForm({ lead, onSubmit, onCancel, isSubmitting }) {
  const { isAdmin, currentUser } = useAccessControl();
  const [searching, setSearching] = useState(false);
  const [form, setForm] = useState({
    name: lead?.name || '',
    person_type: lead?.person_type || 'PF',
    document_number: lead?.document_number || '',
    phone: lead?.phone || '',
    email: lead?.email || '',
    practice_area: lead?.practice_area || 'Cível',
    origin: lead?.origin || 'whatsapp',
    stage: lead?.stage || 'novo_contato',
    estimated_value: lead?.estimated_value ?? '',
    summary: lead?.summary || '',
    responsible_user_id: lead?.responsible_user_id || currentUser?.id || '',
    responsible_name: lead?.responsible_name || currentUser?.full_name || '',
  });

  const set = (field, value) => setForm(prev => ({ ...prev, [field]: value }));

  const { data: users = [] } = useQuery({
    queryKey: ['users'],
    queryFn: () => apiClient.entities.User.list(),
    enabled: isAdmin,
  });

  const lookupCnpj = async () => {
    const digits = form.document_number.replace(/\D/g, '');
    if (digits.length !== 14) {
      toast.error('Informe um CNPJ com 14 dígitos');
      return;
    }
    setSearching(true);
    try {
      const response = await apiClient.functions.invoke('brasilApiLookup', { action: 'cnpj', cnpj: digits });
      const data = response.data || {};
      setForm(prev => ({
        ...prev,
        name: data.razao_social || prev.name,
        phone: data.phone || prev.phone,
        email: data.email || prev.email,
        summary: prev.summary || [data.razao_social, data.situacao_cadastral].filter(Boolean).join(' · '),
      }));
      toast.success('Dados do CNPJ importados da BrasilAPI');
    } catch (error) {
      toast.error(error?.response?.data?.error || 'Não foi possível consultar o CNPJ agora.');
    } finally {
      setSearching(false);
    }
  };

  const handleSubmit = (event) => {
    event.preventDefault();
    if (!form.name.trim()) {
      toast.error('Informe o nome do contato');
      return;
    }
    const responsible = users.find(user => user.id === form.responsible_user_id);
    onSubmit({
      ...form,
      name: form.name.trim(),
      estimated_value: form.estimated_value === '' ? null : Number(form.estimated_value),
      responsible_name: responsible?.full_name || form.responsible_name || '',
    });
  };

  return (
    <form onSubmit={handleSubmit} className="space-y-4">
      <div className="grid grid-cols-1 sm:grid-cols-2 gap-4">
        <div className="space-y-2">
          <Label>Tipo</Label>
          <Select value={form.person_type} onValueChange={value => set('person_type', value)}>
            <SelectTrigger><SelectValue /></SelectTrigger>
            <SelectContent>
              <SelectItem value="PF">Pessoa Física</SelectItem>
              <SelectItem value="PJ">Pessoa Jurídica</SelectItem>
            </SelectContent>
          </Select>
        </div>

        <div className="space-y-2">
          <Label>CPF / CNPJ</Label>
          <div className="flex gap-2">
            <Input
              value={form.document_number}
              onChange={event => set('document_number', event.target.value)}
              placeholder={form.person_type === 'PJ' ? '00.000.000/0000-00' : '000.000.000-00'}
            />
            {form.person_type === 'PJ' && (
              <Button type="button" variant="outline" size="sm" onClick={lookupCnpj} disabled={searching}>
                {searching ? <Loader2 className="h-3.5 w-3.5 animate-spin" /> : <Database className="h-3.5 w-3.5" />}
              </Button>
            )}
          </div>
        </div>

        <div className="space-y-2 sm:col-span-2">
          <Label>Nome / Razão social *</Label>
          <Input value={form.name} onChange={event => set('name', event.target.value)} placeholder="Nome do contato" />
        </div>

        <div className="space-y-2">
          <Label>Telefone / WhatsApp</Label>
          <Input value={form.phone} onChange={event => set('phone', event.target.value)} placeholder="(11) 99999-9999" />
        </div>

        <div className="space-y-2">
          <Label>E-mail</Label>
          <Input type="email" value={form.email} onChange={event => set('email', event.target.value)} placeholder="contato@email.com" />
        </div>

        <div className="space-y-2">
          <Label>Área de atuação</Label>
          <Select value={form.practice_area} onValueChange={value => set('practice_area', value)}>
            <SelectTrigger><SelectValue /></SelectTrigger>
            <SelectContent>
              {PRACTICE_AREAS.map(area => <SelectItem key={area} value={area}>{area}</SelectItem>)}
            </SelectContent>
          </Select>
        </div>

        <div className="space-y-2">
          <Label>Origem</Label>
          <Select value={form.origin} onValueChange={value => set('origin', value)}>
            <SelectTrigger><SelectValue /></SelectTrigger>
            <SelectContent>
              {Object.entries(LEAD_ORIGINS).map(([value, label]) => <SelectItem key={value} value={value}>{label}</SelectItem>)}
            </SelectContent>
          </Select>
        </div>

        <div className="space-y-2">
          <Label>Etapa do funil</Label>
          <Select value={form.stage} onValueChange={value => set('stage', value)}>
            <SelectTrigger><SelectValue /></SelectTrigger>
            <SelectContent>
              {Object.entries(LEAD_STAGES).map(([value, label]) => <SelectItem key={value} value={value}>{label}</SelectItem>)}
            </SelectContent>
          </Select>
        </div>

        <div className="space-y-2">
          <Label>Valor estimado (R$)</Label>
          <Input
            type="number"
            step="0.01"
            min="0"
            value={form.estimated_value}
            onChange={event => set('estimated_value', event.target.value)}
            placeholder="0,00"
          />
        </div>

        {isAdmin && (
          <div className="space-y-2 sm:col-span-2">
            <Label>Responsável</Label>
            <SearchableSelect
              items={users.map(user => ({ value: user.id, label: user.full_name || user.email, sublabel: user.email }))}
              value={form.responsible_user_id}
              onChange={value => set('responsible_user_id', value)}
              placeholder="Selecione o responsável"
            />
          </div>
        )}

        <div className="space-y-2 sm:col-span-2">
          <Label>Resumo do atendimento</Label>
          <Textarea
            rows={3}
            value={form.summary}
            onChange={event => set('summary', event.target.value)}
            placeholder="O que o contato relatou, urgência, documentos mencionados..."
          />
        </div>
      </div>

      <div className="flex justify-end gap-2 pt-1">
        {onCancel && <Button type="button" variant="outline" onClick={onCancel}>Cancelar</Button>}
        <Button type="submit" disabled={isSubmitting}>
          {isSubmitting && <Loader2 className="h-4 w-4 mr-2 animate-spin" />}
          {lead ? 'Salvar lead' : 'Cadastrar lead'}
        </Button>
      </div>
    </form>
  );
}
