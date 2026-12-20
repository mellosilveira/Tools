import React, { useMemo, useState } from 'react';
import { apiClient } from '@/api/entityClient';
import { useQuery, useQueryClient } from '@tanstack/react-query';
import { Navigate, useNavigate } from 'react-router-dom';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from '@/components/ui/select';
import { Dialog, DialogContent, DialogHeader, DialogTitle } from '@/components/ui/dialog';
import { Skeleton } from '@/components/ui/skeleton';
import { Search, Inbox, ShieldAlert } from 'lucide-react';
import { toast } from 'sonner';
import { useAccessControl } from '@/hooks/useAccessControl';
import DjenSearchPanel from '@/components/publicacoes/DjenSearchPanel';
import PublicationCard from '@/components/publicacoes/PublicationCard';
import OabManagerDialog from '@/components/publicacoes/OabManagerDialog';
import DeadlineForm from '@/components/deadlines/DeadlineForm';
import LegalCaseForm from '@/components/cases/LegalCaseForm';
import { TRIAGE_STATUS, buildDeadlineDescription, onlyDigits } from '@/lib/publicacoes';
import { ACT_TYPE_LABELS } from '@/lib/aiProviders';

const isoDaysAgo = (days) => {
  const date = new Date();
  date.setDate(date.getDate() - days);
  return date.toISOString().slice(0, 10);
};

export default function Publicacoes() {
  const queryClient = useQueryClient();
  const navigate = useNavigate();
  const { currentUser, canAccessProfessional, canCreateDocument, isLoading: loadingAccess } = useAccessControl();

  const [mode, setMode] = useState('oab');
  const [searchForm, setSearchForm] = useState({
    selectedOabId: '',
    manualOabNumber: '',
    manualOabUf: '',
    processoNumber: '',
    dateFrom: isoDaysAgo(7),
    dateTo: new Date().toISOString().slice(0, 10),
  });
  const [syncing, setSyncing] = useState(false);
  const [statusFilter, setStatusFilter] = useState('all');
  const [search, setSearch] = useState('');
  const [expandedId, setExpandedId] = useState(null);
  const [oabDialogOpen, setOabDialogOpen] = useState(false);
  const [deadlineTarget, setDeadlineTarget] = useState(null);
  const [caseTarget, setCaseTarget] = useState(null);
  const [submitting, setSubmitting] = useState(false);

  const { data: oabs = [] } = useQuery({
    queryKey: ['monitored-oabs'],
    queryFn: () => apiClient.entities.MonitoredOab.list('oab_number', 100),
  });

  const { data: publications = [], isLoading } = useQuery({
    queryKey: ['official-publications'],
    queryFn: () => apiClient.entities.OfficialPublication.list('-available_date', 300),
  });

  const { data: cases = [] } = useQuery({
    queryKey: ['cases'],
    queryFn: () => apiClient.entities.LegalCase.list('-created_date', 300),
  });

  const caseById = useMemo(() => new Map(cases.map(item => [item.id, item])), [cases]);

  const invalidate = () => {
    queryClient.invalidateQueries({ queryKey: ['official-publications'] });
    queryClient.invalidateQueries({ queryKey: ['official-publications-pending'] });
  };

  const filtered = useMemo(() => {
    const term = search.trim().toLowerCase();
    const digits = onlyDigits(search);
    return publications.filter(publication => {
      if (statusFilter !== 'all' && publication.triage_status !== statusFilter) return false;
      if (!term) return true;
      const haystack = [
        publication.cnj_number, publication.court_acronym, publication.communication_type, publication.content_text,
      ].filter(Boolean).join(' ').toLowerCase();
      return haystack.includes(term) || (digits && onlyDigits(publication.cnj_number).includes(digits));
    });
  }, [publications, statusFilter, search]);

  const counters = useMemo(() => ({
    nova: publications.filter(p => p.triage_status === 'nova').length,
    prazo_criado: publications.filter(p => p.triage_status === 'prazo_criado').length,
  }), [publications]);

  const handleSync = async () => {
    const monitored = oabs.find(oab => oab.id === searchForm.selectedOabId);
    const numeroOab = monitored?.oab_number || onlyDigits(searchForm.manualOabNumber);
    const ufOab = monitored?.oab_uf || searchForm.manualOabUf;
    const payload = mode === 'oab'
      ? { numeroOab, ufOab, dataInicio: searchForm.dateFrom, dataFim: searchForm.dateTo, itensPorPagina: 50 }
      : { numeroProcesso: onlyDigits(searchForm.processoNumber), dataInicio: searchForm.dateFrom, dataFim: searchForm.dateTo, itensPorPagina: 50 };

    setSyncing(true);
    try {
      const response = await apiClient.functions.invoke('djenSync', payload);
      const items = response.data?.items || [];
      if (!items.length) {
        toast.info('Nenhuma publicação encontrada no DJEN para os filtros informados.');
        return;
      }

      const existing = await apiClient.entities.OfficialPublication.filter({
        external_id: { $in: items.map(item => item.external_id) },
      });
      const existingIds = new Set(existing.map(item => item.external_id));
      const byCnj = new Map(cases.map(item => [onlyDigits(item.cnj_number), item]));

      const toCreate = items
        .filter(item => !existingIds.has(item.external_id))
        .map(item => {
          const match = item.cnj_digits ? byCnj.get(item.cnj_digits) : null;
          return {
            company_id: currentUser?.company_id || '',
            external_id: item.external_id,
            case_id: match?.id || '',
            cnj_number: item.cnj_number || '',
            cnj_digits: item.cnj_digits || '',
            court_acronym: item.court_acronym || '',
            communication_type: item.communication_type || 'Comunicação',
            available_date: item.available_date || null,
            content_text: item.content_text || '',
            raw_source_url: item.raw_source_url || '',
            lawyer_name: item.lawyer_name || '',
            oab_reference: numeroOab ? `${numeroOab}${ufOab ? `/${ufOab}` : ''}` : '',
            triage_status: 'nova',
            created_at: new Date().toISOString(),
          };
        });

      if (toCreate.length) await apiClient.entities.OfficialPublication.bulkCreate(toCreate);

      if (monitored?.id) {
        await apiClient.entities.MonitoredOab.update(monitored.id, { last_synced_at: new Date().toISOString() });
        queryClient.invalidateQueries({ queryKey: ['monitored-oabs'] });
      }

      invalidate();
      const already = items.length - toCreate.length;
      toast.success(`${toCreate.length} nova(s) publicação(ões) importada(s)${already > 0 ? ` · ${already} já existiam` : ''}`);
    } catch (error) {
      toast.error(error?.response?.data?.error || 'Não foi possível consultar o DJEN agora.');
    } finally {
      setSyncing(false);
    }
  };

  const updateTriage = async (publication, triageStatus) => {
    try {
      await apiClient.entities.OfficialPublication.update(publication.id, { triage_status: triageStatus });
      invalidate();
      if (triageStatus === 'descartada') toast.success('Publicação descartada');
      if (triageStatus === 'lida') toast.success('Publicação marcada como lida');
    } catch {
      toast.error('Não foi possível atualizar a triagem');
    }
  };

  const handleCreateDeadline = async (data) => {
    if (!deadlineTarget) return;
    setSubmitting(true);
    try {
      await apiClient.entities.LegalDeadline.create(data);
      await apiClient.entities.OfficialPublication.update(deadlineTarget.id, { triage_status: 'prazo_criado' });
      queryClient.invalidateQueries({ queryKey: ['deadlines'] });
      invalidate();
      toast.success('Prazo criado a partir da publicação');
      setDeadlineTarget(null);
    } catch {
      toast.error('Não foi possível criar o prazo');
    } finally {
      setSubmitting(false);
    }
  };

  const handleCreateCase = async (data) => {
    if (!caseTarget) return;
    setSubmitting(true);
    try {
      const created = await apiClient.entities.LegalCase.create({
        ...data,
        company_id: currentUser?.company_id || '',
        created_at: new Date().toISOString(),
      });
      await apiClient.entities.OfficialPublication.update(caseTarget.id, { case_id: created.id });
      queryClient.invalidateQueries({ queryKey: ['cases'] });
      invalidate();
      toast.success('Processo cadastrado e vinculado à publicação');
      setCaseTarget(null);
    } catch {
      toast.error('Não foi possível cadastrar o processo');
    } finally {
      setSubmitting(false);
    }
  };

  if (loadingAccess) return null;
  if (!canAccessProfessional) return <Navigate to="/training" replace />;

  return (
    <div className="space-y-6">
      <div className="flex flex-col sm:flex-row sm:items-end justify-between gap-3">
        <div>
          <h1 className="font-heading text-2xl md:text-3xl font-bold flex items-center gap-2">
            <Inbox className="h-6 w-6 text-primary" /> Publicações (DJEN)
          </h1>
          <p className="text-sm text-muted-foreground mt-1">
            Intimações e comunicações oficiais do Diário de Justiça Eletrônico Nacional
          </p>
        </div>
        <p className="text-xs text-muted-foreground flex items-center gap-1.5">
          <ShieldAlert className="h-3.5 w-3.5 text-primary/60" /> Fonte oficial · CNJ / PJe
        </p>
      </div>

      <DjenSearchPanel
        oabs={oabs}
        mode={mode}
        onModeChange={setMode}
        form={searchForm}
        setForm={setSearchForm}
        onSync={handleSync}
        syncing={syncing}
        onManageOabs={() => setOabDialogOpen(true)}
        canSync={canCreateDocument}
      />

      <div className="flex flex-wrap items-center gap-2">
        <div className="relative flex-1 min-w-52">
          <Search className="absolute left-3 top-1/2 -translate-y-1/2 h-4 w-4 text-muted-foreground" />
          <Input
            className="pl-9"
            placeholder="Buscar por processo, tribunal ou teor..."
            value={search}
            onChange={e => setSearch(e.target.value)}
          />
        </div>
        <Select value={statusFilter} onValueChange={setStatusFilter}>
          <SelectTrigger className="w-48"><SelectValue placeholder="Triagem" /></SelectTrigger>
          <SelectContent>
            <SelectItem value="all">Todas as publicações</SelectItem>
            {Object.entries(TRIAGE_STATUS).map(([value, config]) => (
              <SelectItem key={value} value={value}>{config.label}</SelectItem>
            ))}
          </SelectContent>
        </Select>
        <span className="text-[11px] text-muted-foreground">
          {counters.nova} nova(s) · {counters.prazo_criado} com prazo criado
        </span>
      </div>

      {isLoading ? (
        <div className="space-y-3">
          {[...Array(3)].map((_, i) => <Skeleton key={i} className="h-40 rounded-xl" />)}
        </div>
      ) : filtered.length === 0 ? (
        <div className="py-20 text-center bg-card rounded-xl border">
          <Inbox className="h-12 w-12 text-muted-foreground/20 mx-auto mb-3" />
          <p className="text-sm font-medium text-muted-foreground">Nenhuma publicação encontrada</p>
          <p className="text-xs text-muted-foreground/70 mt-1">Execute uma busca no DJEN ou ajuste os filtros de triagem.</p>
        </div>
      ) : (
        <div className="space-y-3">
          {filtered.map(publication => (
            <PublicationCard
              key={publication.id}
              publication={publication}
              expanded={expandedId === publication.id}
              caseTitle={caseById.get(publication.case_id)?.title}
              onToggle={() => setExpandedId(prev => (prev === publication.id ? null : publication.id))}
              onMarkRead={() => updateTriage(publication, 'lida')}
              onDiscard={() => updateTriage(publication, 'descartada')}
              onCreateDeadline={() => setDeadlineTarget(publication)}
              onCreateCase={() => setCaseTarget(publication)}
              onOpenCase={() => publication.case_id && navigate(`/cases/${publication.case_id}`)}
              onAiSuggestion={(item, suggestion) => setDeadlineTarget({ ...item, ai: suggestion })}
              canAct={canCreateDocument}
            />
          ))}
        </div>
      )}

      <OabManagerDialog open={oabDialogOpen} onOpenChange={setOabDialogOpen} />

      <Dialog open={!!deadlineTarget} onOpenChange={(open) => { if (!open) setDeadlineTarget(null); }}>
        <DialogContent className="max-w-3xl max-h-[90vh] overflow-y-auto">
          <DialogHeader><DialogTitle className="font-heading">Criar prazo a partir da publicação</DialogTitle></DialogHeader>
          {deadlineTarget && (
            <DeadlineForm
              key={deadlineTarget.id}
              defaults={{
                caseId: deadlineTarget.case_id || '',
                caseTitle: caseById.get(deadlineTarget.case_id)?.title || '',
                clientId: caseById.get(deadlineTarget.case_id)?.client_id || '',
                clientName: caseById.get(deadlineTarget.case_id)?.client_name || '',
                title: deadlineTarget.ai
                  ? `${ACT_TYPE_LABELS[deadlineTarget.ai.act_type] || 'Intimação'}${deadlineTarget.cnj_number ? ` — ${deadlineTarget.cnj_number}` : ''}`
                  : `${deadlineTarget.communication_type || 'Intimação'}${deadlineTarget.cnj_number ? ` — ${deadlineTarget.cnj_number}` : ''}`,
                description: deadlineTarget.ai?.next_step
                  ? `${buildDeadlineDescription(deadlineTarget)}\n\nSugestão da IA: ${deadlineTarget.ai.next_step}`
                  : buildDeadlineDescription(deadlineTarget),
                daysCount: Number(deadlineTarget.ai?.suggested_days) > 0 ? deadlineTarget.ai.suggested_days : '',
                countingRule: deadlineTarget.ai?.counting_rule || undefined,
                publicationDate: deadlineTarget.available_date || '',
              }}
              onSubmit={handleCreateDeadline}
              onCancel={() => setDeadlineTarget(null)}
              isSubmitting={submitting}
            />
          )}
        </DialogContent>
      </Dialog>

      <Dialog open={!!caseTarget} onOpenChange={(open) => { if (!open) setCaseTarget(null); }}>
        <DialogContent className="max-w-2xl max-h-[90vh] overflow-y-auto">
          <DialogHeader><DialogTitle className="font-heading">Cadastrar processo a partir da publicação</DialogTitle></DialogHeader>
          {caseTarget && canCreateDocument && (
            <LegalCaseForm
              key={caseTarget.id}
              defaultCnj={caseTarget.cnj_number || ''}
              onSubmit={handleCreateCase}
              onCancel={() => setCaseTarget(null)}
              isSubmitting={submitting}
            />
          )}
          {caseTarget && !canCreateDocument && (
            <p className="text-sm text-muted-foreground">
              Seu perfil não pode cadastrar processos. Peça a um advogado ou gestor do escritório para incluir este número no sistema.
            </p>
          )}
        </DialogContent>
      </Dialog>
    </div>
  );
}
