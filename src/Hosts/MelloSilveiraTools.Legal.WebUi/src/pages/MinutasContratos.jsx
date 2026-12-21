import React, { useEffect, useMemo, useRef, useState } from 'react';
import { apiClient } from '@/api/entityClient';
import { useQuery, useQueryClient } from '@tanstack/react-query';
import { useNavigate } from 'react-router-dom';
import { Tabs, TabsContent, TabsList, TabsTrigger } from '@/components/ui/tabs';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from '@/components/ui/select';
import { FileSignature, LayoutGrid, List, Search, Plus, Lock, Loader2 } from 'lucide-react';
import { toast } from 'sonner';
import { useAccessControl } from '@/hooks/useAccessControl';
import ContractKanban from '@/components/minutas/ContractKanban';
import ContractTable from '@/components/minutas/ContractTable';
import TemplateLibrary from '@/components/minutas/TemplateLibrary';
import TemplateFormDialog from '@/components/minutas/TemplateFormDialog';
import GenerateContractDialog from '@/components/minutas/GenerateContractDialog';
import {
  DOC_TYPES, LIFECYCLE, LIFECYCLE_ORDER, isExpiringSoon, ensureSeedTemplates,
} from '@/lib/minutas';

export default function MinutasContratos() {
  const navigate = useNavigate();
  const queryClient = useQueryClient();
  const params = new URLSearchParams(window.location.search);
  const { currentUser, canAccessMinutas, canCreateDocument, isLoading: loadingAccess } = useAccessControl();
  const companyId = currentUser?.company_id || '';

  const [tab, setTab] = useState(params.get('tab') === 'modelos' ? 'modelos' : 'contratos');
  const [view, setView] = useState('kanban');
  const [filters, setFilters] = useState({
    search: '',
    type: 'all',
    status: params.get('status') || 'all',
    client: 'all',
    responsible: 'all',
    expiring: 'all',
  });
  const [generateOpen, setGenerateOpen] = useState(false);
  const [generateTemplateId, setGenerateTemplateId] = useState('');
  const [templateDialog, setTemplateDialog] = useState({ open: false, template: null });
  const seeded = useRef(false);

  const { data: contracts = [], isLoading: loadingContracts } = useQuery({
    queryKey: ['contracts'],
    queryFn: () => apiClient.entities.ContractDocument.list('-updated_date', 300),
  });

  const { data: clients = [] } = useQuery({
    queryKey: ['clients'],
    queryFn: () => apiClient.entities.Client.list('name', 300),
  });

  const templatesQuery = useQuery({
    queryKey: ['document-templates', companyId],
    queryFn: async () => {
      const page = await apiClient.entities.DocumentTemplate.filter(
        { company_id: companyId },
        { sort: '-updated_at', limit: 200 },
      );
      return page.items;
    },
    enabled: !!companyId,
  });
  const templates = templatesQuery.data || [];

  useEffect(() => {
    if (seeded.current || !companyId || !canCreateDocument || !templatesQuery.isSuccess || templates.length > 0) return;
    seeded.current = true;
    ensureSeedTemplates(companyId, currentUser?.id)
      .then(() => queryClient.invalidateQueries({ queryKey: ['document-templates', companyId] }))
      .catch(() => { seeded.current = false; });
  }, [companyId, templatesQuery.isSuccess, templates.length, currentUser?.id, queryClient]);

  const responsibleOptions = useMemo(() => {
    const names = contracts.map((contract) => contract.responsible_name).filter(Boolean);
    return Array.from(new Set(names));
  }, [contracts]);

  const filtered = useMemo(() => {
    const term = filters.search.trim().toLowerCase();
    return contracts.filter((contract) => {
      if (filters.type !== 'all' && contract.doc_type !== filters.type) return false;
      if (filters.status !== 'all' && contract.lifecycle_status !== filters.status) return false;
      if (filters.client !== 'all' && contract.client_id !== filters.client) return false;
      if (filters.responsible !== 'all' && contract.responsible_name !== filters.responsible) return false;
      if (filters.expiring === '30' && !isExpiringSoon(contract, 30)) return false;
      if (filters.expiring === '60' && !isExpiringSoon(contract, 60)) return false;
      if (term) {
        const haystack = [contract.title, contract.client_name, contract.case_title, contract.template_title]
          .filter(Boolean).join(' ').toLowerCase();
        if (!haystack.includes(term)) return false;
      }
      return true;
    });
  }, [contracts, filters]);

  const handleStatusChange = async (contract, status) => {
    try {
      await apiClient.entities.ContractDocument.update(contract.id, {
        lifecycle_status: status,
        updated_at: new Date().toISOString(),
      });
      queryClient.invalidateQueries({ queryKey: ['contracts'] });
      toast.success(`Movido para ${LIFECYCLE[status].label}`);
    } catch {
      toast.error('Não foi possível alterar a etapa');
    }
  };

  const openGenerate = (templateId = '') => {
    setGenerateTemplateId(templateId);
    setGenerateOpen(true);
  };

  if (loadingAccess) {
    return (
      <div className="flex items-center justify-center py-24">
        <Loader2 className="h-6 w-6 animate-spin text-primary" />
      </div>
    );
  }

  if (!canAccessMinutas) {
    return (
      <div className="py-24 text-center">
        <Lock className="h-10 w-10 text-muted-foreground/30 mx-auto mb-3" />
        <p className="font-heading text-lg font-semibold">Módulo restrito ao ambiente jurídico</p>
        <p className="text-sm text-muted-foreground mt-1">Seu perfil não tem acesso a minutas e contratos.</p>
      </div>
    );
  }

  const expiringCount = contracts.filter((contract) => isExpiringSoon(contract, 30)).length;

  return (
    <div className="space-y-5">
      <div className="flex flex-col sm:flex-row sm:items-end justify-between gap-3">
        <div>
          <h1 className="font-heading text-2xl md:text-3xl font-bold">Minutas & Contratos</h1>
          <p className="text-muted-foreground mt-1 text-sm">
            Modelos inteligentes, ciclo de vida contratual e assinatura eletrônica gratuita (Lei 14.063/2020).
          </p>
        </div>
        {canCreateDocument && (
          <Button onClick={() => openGenerate()}>
            <Plus className="h-4 w-4 mr-1.5" /> Gerar Minuta / Contrato
          </Button>
        )}
      </div>

      <Tabs value={tab} onValueChange={setTab}>
        <TabsList className="w-full justify-start">
          <TabsTrigger value="contratos">Minutas & Contratos (CLM)</TabsTrigger>
          <TabsTrigger value="modelos">Biblioteca de Modelos</TabsTrigger>
        </TabsList>

        <TabsContent value="contratos" className="mt-4 space-y-4">
          <div className="flex flex-wrap items-center gap-2">
            <div className="relative flex-1 min-w-[200px]">
              <Search className="h-4 w-4 absolute left-3 top-1/2 -translate-y-1/2 text-muted-foreground" />
              <Input
                value={filters.search}
                onChange={(event) => setFilters((prev) => ({ ...prev, search: event.target.value }))}
                placeholder="Buscar por título, cliente ou processo"
                className="pl-9"
              />
            </div>
            <Select value={filters.type} onValueChange={(value) => setFilters((prev) => ({ ...prev, type: value }))}>
              <SelectTrigger className="w-[170px]"><SelectValue placeholder="Tipo" /></SelectTrigger>
              <SelectContent>
                <SelectItem value="all">Todos os tipos</SelectItem>
                {DOC_TYPES.map((item) => <SelectItem key={item.value} value={item.value}>{item.label}</SelectItem>)}
              </SelectContent>
            </Select>
            <Select value={filters.status} onValueChange={(value) => setFilters((prev) => ({ ...prev, status: value }))}>
              <SelectTrigger className="w-[190px]"><SelectValue placeholder="Status" /></SelectTrigger>
              <SelectContent>
                <SelectItem value="all">Todas as etapas</SelectItem>
                {LIFECYCLE_ORDER.map((status) => <SelectItem key={status} value={status}>{LIFECYCLE[status].label}</SelectItem>)}
              </SelectContent>
            </Select>
            <Select value={filters.client} onValueChange={(value) => setFilters((prev) => ({ ...prev, client: value }))}>
              <SelectTrigger className="w-[180px]"><SelectValue placeholder="Cliente" /></SelectTrigger>
              <SelectContent>
                <SelectItem value="all">Todos os clientes</SelectItem>
                {clients.map((client) => <SelectItem key={client.id} value={client.id}>{client.name}</SelectItem>)}
              </SelectContent>
            </Select>
            <Select value={filters.expiring} onValueChange={(value) => setFilters((prev) => ({ ...prev, expiring: value }))}>
              <SelectTrigger className="w-[190px]"><SelectValue placeholder="Vencimento" /></SelectTrigger>
              <SelectContent>
                <SelectItem value="all">Todos os vencimentos</SelectItem>
                <SelectItem value="30">Vence em 30 dias ({expiringCount})</SelectItem>
                <SelectItem value="60">Vence em 60 dias</SelectItem>
              </SelectContent>
            </Select>
            <Select value={filters.responsible} onValueChange={(value) => setFilters((prev) => ({ ...prev, responsible: value }))}>
              <SelectTrigger className="w-[170px]"><SelectValue placeholder="Responsável" /></SelectTrigger>
              <SelectContent>
                <SelectItem value="all">Todos os responsáveis</SelectItem>
                {responsibleOptions.map((name) => <SelectItem key={name} value={name}>{name}</SelectItem>)}
              </SelectContent>
            </Select>
            <div className="flex items-center gap-1 rounded-lg border p-1">
              <Button variant={view === 'kanban' ? 'secondary' : 'ghost'} size="sm" onClick={() => setView('kanban')}>
                <LayoutGrid className="h-3.5 w-3.5 mr-1.5" /> Kanban
              </Button>
              <Button variant={view === 'lista' ? 'secondary' : 'ghost'} size="sm" onClick={() => setView('lista')}>
                <List className="h-3.5 w-3.5 mr-1.5" /> Lista
              </Button>
            </div>
          </div>

          {loadingContracts ? (
            <div className="flex items-center justify-center py-20">
              <Loader2 className="h-6 w-6 animate-spin text-primary" />
            </div>
          ) : contracts.length === 0 ? (
            <div className="py-20 text-center bg-card rounded-xl border">
              <FileSignature className="h-10 w-10 text-muted-foreground/25 mx-auto mb-2" />
              <p className="text-sm text-muted-foreground">Nenhuma minuta gerada ainda</p>
              <p className="text-xs text-muted-foreground/70 mt-1">Gere a primeira a partir da biblioteca de modelos.</p>
              {canCreateDocument && (
                <Button className="mt-4" size="sm" onClick={() => openGenerate()}>
                  <Plus className="h-3.5 w-3.5 mr-1.5" /> Gerar Minuta / Contrato
                </Button>
              )}
            </div>
          ) : view === 'kanban' ? (
            <ContractKanban
              contracts={filtered}
              onSelect={(contract) => navigate(`/minutas/${contract.id}`)}
              onStatusChange={handleStatusChange}
            />
          ) : (
            <ContractTable contracts={filtered} onSelect={(contract) => navigate(`/minutas/${contract.id}`)} />
          )}
        </TabsContent>

        <TabsContent value="modelos" className="mt-4">
          <TemplateLibrary
            templates={templates}
            isLoading={templatesQuery.isLoading}
            canEdit={canCreateDocument}
            onCreate={() => setTemplateDialog({ open: true, template: null })}
            onEdit={(template) => setTemplateDialog({ open: true, template })}
            onGenerate={(template) => openGenerate(template.id)}
          />
        </TabsContent>
      </Tabs>

      <GenerateContractDialog
        open={generateOpen}
        onClose={() => setGenerateOpen(false)}
        defaultTemplateId={generateTemplateId}
      />

      <TemplateFormDialog
        open={templateDialog.open}
        onClose={() => setTemplateDialog({ open: false, template: null })}
        template={templateDialog.template}
        companyId={companyId}
        userId={currentUser?.id}
        onSaved={() => queryClient.invalidateQueries({ queryKey: ['document-templates', companyId] })}
      />
    </div>
  );
}
