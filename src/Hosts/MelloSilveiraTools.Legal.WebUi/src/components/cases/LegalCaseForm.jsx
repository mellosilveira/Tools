import React, { useState } from 'react';
import { apiClient } from '@/api/entityClient';
import { useQuery } from '@tanstack/react-query';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { Label } from '@/components/ui/label';
import { Textarea } from '@/components/ui/textarea';
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from '@/components/ui/select';
import { Switch } from '@/components/ui/switch';
import { Loader2, Database, ShieldCheck } from 'lucide-react';
import { toast } from 'sonner';
import SearchableSelect from '@/components/common/SearchableSelect';
import ClientSelect from '@/components/documents/ClientSelect';
import { useAccessControl } from '@/hooks/useAccessControl';
import { CASE_TYPE_LABELS, PRACTICE_AREAS, formatCNJ } from '@/lib/legalLabels';
import { TRIBUNAL_OPTIONS } from '@/lib/publicacoes';

const ALL_LEVELS = [
  { value: 'público', label: 'Público' },
  { value: 'interno', label: 'Interno' },
  { value: 'confidencial', label: 'Confidencial' },
  { value: 'restrito', label: 'Restrito' },
];

export default function LegalCaseForm({ legalCase, onSubmit, onCancel, isSubmitting, defaultClientId, defaultCnj }) {
  const { isAdmin, currentUser, allowedLevels } = useAccessControl();
  const [searchingDatajud, setSearchingDatajud] = useState(false);
  const [datajudAlias, setDatajudAlias] = useState('auto');
  const [form, setForm] = useState({
    client_id: legalCase?.client_id || defaultClientId || '',
    client_name: legalCase?.client_name || '',
    title: legalCase?.title || '',
    case_type: legalCase?.case_type || 'contencioso',
    cnj_number: legalCase?.cnj_number || defaultCnj || '',
    practice_area: legalCase?.practice_area || 'Cível',
    court_or_organ: legalCase?.court_or_organ || '',
    opposing_party: legalCase?.opposing_party || '',
    case_value: legalCase?.case_value ?? '',
    status: legalCase?.status || 'ativo',
    confidentiality_level: legalCase?.confidentiality_level || 'interno',
    responsible_user_id: legalCase?.responsible_user_id || currentUser?.id || '',
    description: legalCase?.description || '',
    visible_to_client: legalCase?.visible_to_client || false,
    client_friendly_summary: legalCase?.client_friendly_summary || '',
  });

  const { data: users = [] } = useQuery({
    queryKey: ['users'],
    queryFn: () => apiClient.entities.User.list(),
    enabled: isAdmin,
  });

  const { data: clients = [] } = useQuery({
    queryKey: ['clients'],
    queryFn: () => apiClient.entities.Client.list('name', 300),
  });

  const set = (field, value) => setForm(prev => ({ ...prev, [field]: value }));

  const handleDatajudLookup = async () => {
    const digits = form.cnj_number.replace(/\D/g, '');
    if (digits.length !== 20) {
      toast.error('Informe o número CNJ completo (20 dígitos)');
      return;
    }
    setSearchingDatajud(true);
    try {
      const response = await apiClient.functions.invoke('datajudQuery', {
        cnjNumber: digits,
        alias: datajudAlias === 'auto' ? undefined : datajudAlias,
      });
      const data = response.data || {};
      if (!data.found) {
        toast.error(data.error || 'Processo não localizado no DataJud');
        return;
      }
      const summary = [
        data.classe ? `Classe: ${data.classe}` : null,
        data.assuntos?.length ? `Assuntos: ${data.assuntos.join(', ')}` : null,
        data.data_ajuizamento ? `Ajuizado em ${new Date(data.data_ajuizamento).toLocaleDateString('pt-BR')}` : null,
      ].filter(Boolean).join(' · ');

      setForm(prev => ({
        ...prev,
        title: prev.title || data.classe || '',
        court_or_organ: [data.orgao_julgador, data.tribunal].filter(Boolean).join(' · ') || prev.court_or_organ,
        description: summary
          ? (prev.description ? `${prev.description}\n\n${summary}` : summary)
          : prev.description,
      }));
      toast.success(`Dados do ${data.tribunal} importados do DataJud`);
    } catch (error) {
      toast.error(error?.response?.data?.error || 'Não foi possível consultar o DataJud agora.');
    } finally {
      setSearchingDatajud(false);
    }
  };

  const levels = allowedLevels?.length
    ? ALL_LEVELS.filter(l => allowedLevels.includes(l.value))
    : ALL_LEVELS;

  const handleClientChange = (clientId) => {
    const client = clients.find(c => c.id === clientId);
    setForm(prev => ({ ...prev, client_id: clientId, client_name: client?.name || '' }));
  };

  const handleSubmit = (e) => {
    e.preventDefault();
    if (!form.title.trim() || !form.client_id) {
      toast.error('Informe o cliente e o título do caso');
      return;
    }
    const { client_name, ...rest } = form;
    onSubmit({
      ...rest,
      client_name: client_name || clients.find(c => c.id === form.client_id)?.name || '',
      case_value: form.case_value === '' ? undefined : Number(form.case_value),
    });
  };

  const responsibleItems = users.map(u => ({ value: u.id, label: u.full_name || u.email, sublabel: u.email }));

  return (
    <form onSubmit={handleSubmit} className="space-y-4">
      <div className="grid grid-cols-1 sm:grid-cols-2 gap-4">
        <div className="space-y-2 sm:col-span-2">
          <Label>Cliente *</Label>
          <ClientSelect value={form.client_id} onChange={handleClientChange} />
        </div>

        <div className="space-y-2 sm:col-span-2">
          <Label htmlFor="case-title">Título do processo/caso *</Label>
          <Input id="case-title" value={form.title} onChange={e => set('title', e.target.value)} placeholder="Ex: Ação trabalhista — verbas rescisórias" />
        </div>

        <div className="space-y-2">
          <Label>Natureza</Label>
          <Select value={form.case_type} onValueChange={v => set('case_type', v)}>
            <SelectTrigger><SelectValue /></SelectTrigger>
            <SelectContent>
              {Object.entries(CASE_TYPE_LABELS).map(([v, l]) => <SelectItem key={v} value={v}>{l}</SelectItem>)}
            </SelectContent>
          </Select>
        </div>

        <div className="space-y-2">
          <Label>Área de atuação</Label>
          <Select value={form.practice_area} onValueChange={v => set('practice_area', v)}>
            <SelectTrigger><SelectValue /></SelectTrigger>
            <SelectContent>
              {PRACTICE_AREAS.map(area => <SelectItem key={area} value={area}>{area}</SelectItem>)}
            </SelectContent>
          </Select>
        </div>

        <div className="space-y-2">
          <Label htmlFor="case-cnj">Número CNJ</Label>
          <Input id="case-cnj" value={form.cnj_number} onChange={e => set('cnj_number', formatCNJ(e.target.value))} placeholder="0000000-00.0000.0.00.0000" />
          <div className="flex gap-2">
            <Button type="button" variant="outline" size="sm" className="flex-1" onClick={handleDatajudLookup} disabled={searchingDatajud}>
              {searchingDatajud ? <Loader2 className="h-3.5 w-3.5 mr-1.5 animate-spin" /> : <Database className="h-3.5 w-3.5 mr-1.5" />}
              Buscar dados no DataJud
            </Button>
            <Select value={datajudAlias} onValueChange={setDatajudAlias}>
              <SelectTrigger className="w-28"><SelectValue /></SelectTrigger>
              <SelectContent>
                <SelectItem value="auto">Auto (CNJ)</SelectItem>
                {TRIBUNAL_OPTIONS.map(option => (
                  <SelectItem key={option.value} value={option.value}>{option.label}</SelectItem>
                ))}
              </SelectContent>
            </Select>
          </div>
        </div>

        <div className="space-y-2">
          <Label htmlFor="case-value">Valor da causa (R$)</Label>
          <Input id="case-value" type="number" step="0.01" min="0" value={form.case_value} onChange={e => set('case_value', e.target.value)} placeholder="0,00" />
        </div>

        <div className="space-y-2">
          <Label htmlFor="case-court">Tribunal / Vara / Órgão</Label>
          <Input id="case-court" value={form.court_or_organ} onChange={e => set('court_or_organ', e.target.value)} placeholder="Ex: 3ª Vara do Trabalho de São Paulo" />
        </div>

        <div className="space-y-2">
          <Label htmlFor="case-opposing">Parte contrária</Label>
          <Input id="case-opposing" value={form.opposing_party} onChange={e => set('opposing_party', e.target.value)} placeholder="Nome da parte contrária" />
        </div>

        <div className="space-y-2">
          <Label>Situação</Label>
          <Select value={form.status} onValueChange={v => set('status', v)}>
            <SelectTrigger><SelectValue /></SelectTrigger>
            <SelectContent>
              <SelectItem value="ativo">Ativo</SelectItem>
              <SelectItem value="suspenso">Suspenso</SelectItem>
              <SelectItem value="encerrado">Encerrado</SelectItem>
              <SelectItem value="arquivado">Arquivado</SelectItem>
            </SelectContent>
          </Select>
        </div>

        <div className="space-y-2">
          <Label>Confidencialidade *</Label>
          <Select value={form.confidentiality_level} onValueChange={v => set('confidentiality_level', v)}>
            <SelectTrigger><SelectValue /></SelectTrigger>
            <SelectContent>
              {levels.map(l => <SelectItem key={l.value} value={l.value}>{l.label}</SelectItem>)}
            </SelectContent>
          </Select>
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
          <Label htmlFor="case-description">Resumo do caso</Label>
          <Textarea id="case-description" value={form.description} onChange={e => set('description', e.target.value)} placeholder="Contexto, estratégia e observações..." className="h-24" />
        </div>

        <div className="sm:col-span-2 rounded-lg border p-3 space-y-3">
          <div className="flex items-center justify-between gap-3">
            <div>
              <p className="text-sm font-medium flex items-center gap-1.5">
                <ShieldCheck className="h-3.5 w-3.5 text-primary/60" /> Visível no Portal do Cliente
              </p>
              <p className="text-[11px] text-muted-foreground">
                O cliente vinculado acompanha este caso, sua linha do tempo liberada e os documentos marcados.
              </p>
            </div>
            <Switch
              checked={form.visible_to_client}
              onCheckedChange={value => set('visible_to_client', value)}
            />
          </div>
          {form.visible_to_client && (
            <div className="space-y-1.5">
              <Label htmlFor="case-friendly">Resumo em linguagem simples (opcional)</Label>
              <Textarea
                id="case-friendly"
                rows={2}
                value={form.client_friendly_summary}
                onChange={e => set('client_friendly_summary', e.target.value)}
                placeholder="Ex: o processo está em andamento e aguardamos a decisão do juiz."
              />
            </div>
          )}
        </div>
      </div>

      <div className="flex justify-end gap-3 pt-2">
        {onCancel && <Button type="button" variant="outline" onClick={onCancel}>Cancelar</Button>}
        <Button type="submit" disabled={isSubmitting}>
          {isSubmitting && <Loader2 className="h-4 w-4 mr-2 animate-spin" />}
          {legalCase ? 'Salvar Alterações' : 'Cadastrar Caso'}
        </Button>
      </div>
    </form>
  );
}
