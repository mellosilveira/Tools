import React, { useState } from 'react';
import { apiClient } from '@/api/entityClient';
import { useQuery } from '@tanstack/react-query';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { Label } from '@/components/ui/label';
import { Textarea } from '@/components/ui/textarea';
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from '@/components/ui/select';
import { Loader2, Search } from 'lucide-react';
import { toast } from 'sonner';
import SearchableSelect from '@/components/common/SearchableSelect';
import { useAccessControl } from '@/hooks/useAccessControl';
import { formatDocNumber } from '@/lib/legalLabels';

export default function ClientForm({ client, onSubmit, onCancel, isSubmitting }) {
  const { isAdmin, currentUser } = useAccessControl();
  const [lookup, setLookup] = useState(null);
  const [form, setForm] = useState({
    person_type: client?.person_type || 'PF',
    name: client?.name || '',
    trade_name: client?.trade_name || '',
    registration_status: client?.registration_status || '',
    document_number: client?.document_number || '',
    email: client?.email || '',
    phone: client?.phone || '',
    zip_code: client?.zip_code || '',
    street: client?.street || '',
    address_number: client?.address_number || '',
    neighborhood: client?.neighborhood || '',
    city: client?.city || '',
    state: client?.state || '',
    status: client?.status || 'ativo',
    responsible_user_id: client?.responsible_user_id || currentUser?.id || '',
    notes: client?.notes || '',
  });

  const { data: users = [] } = useQuery({
    queryKey: ['users'],
    queryFn: () => apiClient.entities.User.list(),
    enabled: isAdmin,
  });

  const set = (field, value) => setForm(prev => ({ ...prev, [field]: value }));

  const lookupCnpj = async () => {
    const digits = form.document_number.replace(/\D/g, '');
    if (digits.length !== 14) {
      toast.error('Informe um CNPJ com 14 dígitos');
      return;
    }
    setLookup('cnpj');
    try {
      const response = await apiClient.functions.invoke('brasilApiLookup', { action: 'cnpj', cnpj: digits });
      const data = response.data || {};
      setForm(prev => ({
        ...prev,
        name: data.razao_social || prev.name,
        trade_name: data.nome_fantasia || prev.trade_name,
        registration_status: data.situacao_cadastral || prev.registration_status,
        email: data.email || prev.email,
        phone: data.phone || prev.phone,
        zip_code: data.zip_code || prev.zip_code,
        street: data.street || prev.street,
        address_number: data.address_number || prev.address_number,
        neighborhood: data.neighborhood || prev.neighborhood,
        city: data.city || prev.city,
        state: data.state || prev.state,
        notes: data.partners?.length
          ? `${prev.notes ? `${prev.notes}\n\n` : ''}Quadro societário: ${data.partners.join('; ')}`
          : prev.notes,
      }));
      toast.success('Dados do CNPJ importados da Receita Federal');
    } catch (error) {
      toast.error(error?.response?.data?.error || 'Não foi possível consultar o CNPJ agora.');
    } finally {
      setLookup(null);
    }
  };

  const lookupCep = async () => {
    const digits = form.zip_code.replace(/\D/g, '');
    if (digits.length !== 8) {
      toast.error('Informe um CEP com 8 dígitos');
      return;
    }
    setLookup('cep');
    try {
      const response = await apiClient.functions.invoke('brasilApiLookup', { action: 'cep', cep: digits });
      const data = response.data || {};
      setForm(prev => ({
        ...prev,
        zip_code: data.zip_code || prev.zip_code,
        street: data.street || prev.street,
        neighborhood: data.neighborhood || prev.neighborhood,
        city: data.city || prev.city,
        state: data.state || prev.state,
      }));
      toast.success('Endereço preenchido pelo CEP');
    } catch (error) {
      toast.error(error?.response?.data?.error || 'Não foi possível consultar o CEP agora.');
    } finally {
      setLookup(null);
    }
  };

  const handleSubmit = (e) => {
    e.preventDefault();
    if (!form.name.trim()) {
      toast.error('Informe o nome ou razão social');
      return;
    }
    onSubmit(form);
  };

  const responsibleItems = users.map(u => ({ value: u.id, label: u.full_name || u.email, sublabel: u.email }));

  return (
    <form onSubmit={handleSubmit} className="space-y-4">
      <div className="grid grid-cols-1 sm:grid-cols-2 gap-4">
        <div className="space-y-2">
          <Label>Tipo de pessoa</Label>
          <Select value={form.person_type} onValueChange={v => set('person_type', v)}>
            <SelectTrigger><SelectValue /></SelectTrigger>
            <SelectContent>
              <SelectItem value="PF">Pessoa Física</SelectItem>
              <SelectItem value="PJ">Pessoa Jurídica</SelectItem>
            </SelectContent>
          </Select>
        </div>

        <div className="space-y-2">
          <Label>Situação</Label>
          <Select value={form.status} onValueChange={v => set('status', v)}>
            <SelectTrigger><SelectValue /></SelectTrigger>
            <SelectContent>
              <SelectItem value="ativo">Ativo</SelectItem>
              <SelectItem value="prospect">Prospect</SelectItem>
              <SelectItem value="inativo">Inativo</SelectItem>
            </SelectContent>
          </Select>
        </div>

        <div className="space-y-2 sm:col-span-2">
          <Label htmlFor="client-name">{form.person_type === 'PJ' ? 'Razão social *' : 'Nome completo *'}</Label>
          <Input id="client-name" value={form.name} onChange={e => set('name', e.target.value)} placeholder={form.person_type === 'PJ' ? 'Ex: Silva & Associados Ltda.' : 'Ex: Maria da Silva'} />
        </div>

        <div className="space-y-2">
          <Label htmlFor="client-doc">{form.person_type === 'PJ' ? 'CNPJ' : 'CPF'}</Label>
          <div className="flex gap-2">
            <Input id="client-doc" value={form.document_number} onChange={e => set('document_number', formatDocNumber(e.target.value))} placeholder={form.person_type === 'PJ' ? '00.000.000/0000-00' : '000.000.000-00'} />
            {form.person_type === 'PJ' && (
              <Button
                type="button"
                variant="outline"
                size="sm"
                className="flex-shrink-0"
                onClick={lookupCnpj}
                disabled={lookup === 'cnpj'}
              >
                {lookup === 'cnpj' ? <Loader2 className="h-3.5 w-3.5 animate-spin" /> : <Search className="h-3.5 w-3.5" />}
                <span className="ml-1.5 hidden sm:inline">Buscar</span>
              </Button>
            )}
          </div>
        </div>

        <div className="space-y-2">
          <Label htmlFor="client-phone">Telefone / WhatsApp</Label>
          <Input id="client-phone" value={form.phone} onChange={e => set('phone', e.target.value)} placeholder="(11) 99999-9999" />
        </div>

        <div className="space-y-2 sm:col-span-2">
          <Label htmlFor="client-email">E-mail</Label>
          <Input id="client-email" type="email" value={form.email} onChange={e => set('email', e.target.value)} placeholder="contato@cliente.com" />
        </div>

        {form.person_type === 'PJ' && (
          <>
            <div className="space-y-2">
              <Label htmlFor="client-trade">Nome fantasia</Label>
              <Input id="client-trade" value={form.trade_name} onChange={e => set('trade_name', e.target.value)} placeholder="Nome fantasia" />
            </div>
            <div className="space-y-2">
              <Label htmlFor="client-registration">Situação cadastral</Label>
              <Input id="client-registration" value={form.registration_status} onChange={e => set('registration_status', e.target.value)} placeholder="Ex: Ativa" />
            </div>
          </>
        )}

        <div className="space-y-2 sm:col-span-2 pt-1">
          <p className="text-[11px] uppercase tracking-wider text-muted-foreground font-medium">Endereço</p>
        </div>

        <div className="space-y-2">
          <Label htmlFor="client-cep">CEP</Label>
          <div className="flex gap-2">
            <Input id="client-cep" value={form.zip_code} onChange={e => set('zip_code', e.target.value)} placeholder="00000-000" />
            <Button
              type="button"
              variant="outline"
              size="sm"
              className="flex-shrink-0"
              onClick={lookupCep}
              disabled={lookup === 'cep'}
            >
              {lookup === 'cep' ? <Loader2 className="h-3.5 w-3.5 animate-spin" /> : <Search className="h-3.5 w-3.5" />}
            </Button>
          </div>
        </div>

        <div className="space-y-2">
          <Label htmlFor="client-street">Logradouro</Label>
          <Input id="client-street" value={form.street} onChange={e => set('street', e.target.value)} placeholder="Rua, avenida..." />
        </div>

        <div className="space-y-2">
          <Label htmlFor="client-number">Número / complemento</Label>
          <Input id="client-number" value={form.address_number} onChange={e => set('address_number', e.target.value)} placeholder="123 - sala 4" />
        </div>

        <div className="space-y-2">
          <Label htmlFor="client-neighborhood">Bairro</Label>
          <Input id="client-neighborhood" value={form.neighborhood} onChange={e => set('neighborhood', e.target.value)} placeholder="Bairro" />
        </div>

        <div className="space-y-2">
          <Label htmlFor="client-city">Cidade</Label>
          <Input id="client-city" value={form.city} onChange={e => set('city', e.target.value)} placeholder="Cidade" />
        </div>

        <div className="space-y-2">
          <Label htmlFor="client-state">UF</Label>
          <Input id="client-state" value={form.state} onChange={e => set('state', e.target.value)} placeholder="SP" maxLength={2} />
        </div>

        {isAdmin && (
          <div className="space-y-2 sm:col-span-2">
            <Label>Advogado responsável</Label>
            <SearchableSelect
              items={responsibleItems}
              value={form.responsible_user_id}
              onChange={v => set('responsible_user_id', v)}
              placeholder="Selecione o responsável"
            />
          </div>
        )}

        <div className="space-y-2 sm:col-span-2">
          <Label htmlFor="client-notes">Observações</Label>
          <Textarea id="client-notes" value={form.notes} onChange={e => set('notes', e.target.value)} placeholder="Anotações internas sobre o cliente..." className="h-20" />
        </div>
      </div>

      <div className="flex justify-end gap-3 pt-2">
        {onCancel && <Button type="button" variant="outline" onClick={onCancel}>Cancelar</Button>}
        <Button type="submit" disabled={isSubmitting}>
          {isSubmitting && <Loader2 className="h-4 w-4 mr-2 animate-spin" />}
          {client ? 'Salvar Alterações' : 'Cadastrar Cliente'}
        </Button>
      </div>
    </form>
  );
}
