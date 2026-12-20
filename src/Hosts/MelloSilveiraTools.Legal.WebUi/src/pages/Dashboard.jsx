import React, { useMemo, useState } from 'react';
import { apiClient } from '@/api/entityClient';
import { useQuery } from '@tanstack/react-query';
import { useNavigate } from 'react-router-dom';
import { Users, Scale, FileText, ClipboardCheck, Shield } from 'lucide-react';
import { useAccessControl } from '@/hooks/useAccessControl';
import AccessDeniedCard from '@/components/access/AccessDeniedCard';
import StatsCard from '@/components/dashboard/StatsCard';
import CasesByAreaCard from '@/components/dashboard/CasesByAreaCard';
import DocumentsByCategoryCard from '@/components/dashboard/DocumentsByCategoryCard';
import ExpiringDocumentsCard from '@/components/dashboard/ExpiringDocumentsCard';
import RecentActivityCard from '@/components/dashboard/RecentActivityCard';
import LegalCaseCard from '@/components/cases/LegalCaseCard';
import DeadlineAlerts from '@/components/dashboard/DeadlineAlerts';
import DjenPendingCard from '@/components/dashboard/DjenPendingCard';
import CrmPipelineCard from '@/components/dashboard/CrmPipelineCard';
import PendingClientUploadsCard from '@/components/dashboard/PendingClientUploadsCard';
import ContractAlertsCard from '@/components/dashboard/ContractAlertsCard';
import FinanceSummaryCard from '@/components/dashboard/FinanceSummaryCard';
import DocumentDetail from '@/components/documents/DocumentDetail';
import { Skeleton } from '@/components/ui/skeleton';
import { format } from 'date-fns';
import { ptBR } from 'date-fns/locale';

export default function Dashboard() {
  const navigate = useNavigate();
  const [selectedDoc, setSelectedDoc] = useState(null);
  const {
    filterDocuments, canAccess, currentUser, canManageProfessionalContent, canManageFinance,
    canAccessCrm, canAccessProfessional, canAccessMinutas,
  } = useAccessControl();

  const { data: allDocuments = [], isLoading: loadingDocs } = useQuery({
    queryKey: ['documents'],
    queryFn: () => apiClient.entities.Document.list('-created_date', 200),
  });

  const { data: clients = [], isLoading: loadingClients } = useQuery({
    queryKey: ['clients'],
    queryFn: () => apiClient.entities.Client.list('name', 300),
  });

  const { data: cases = [], isLoading: loadingCases } = useQuery({
    queryKey: ['cases'],
    queryFn: () => apiClient.entities.LegalCase.list('-created_date', 300),
  });

  const { data: deadlines = [] } = useQuery({
    queryKey: ['deadlines'],
    queryFn: () => apiClient.entities.LegalDeadline.list('fatal_due_date', 300),
  });

  const documents = filterDocuments(allDocuments);
  const visibleCases = useMemo(
    () => cases.filter(item => canAccess(item.confidentiality_level)),
    [cases, canAccess]
  );

  const hiddenCount = {
    confidencial: allDocuments.filter(d => d.confidentiality === 'confidencial' && !canAccess('confidencial')).length,
    restrito: allDocuments.filter(d => d.confidentiality === 'restrito' && !canAccess('restrito')).length,
  };

  const stats = {
    activeClients: clients.filter(c => c.status === 'ativo').length,
    activeCases: visibleCases.filter(c => c.status === 'ativo').length,
    documents: documents.length,
    pendingApprovals: documents.filter(d => d.status === 'em_revisão').length,
  };

  const activity = useMemo(() => {
    const items = [
      ...documents.slice(0, 8).map(doc => ({
        id: doc.id, type: 'document', title: doc.title,
        subtitle: 'Documento no cofre', date: doc.created_date,
      })),
      ...visibleCases.slice(0, 8).map(item => ({
        id: item.id, type: 'case', title: item.title,
        subtitle: item.client_name || 'Processo', date: item.created_date,
      })),
      ...clients.slice(0, 8).map(client => ({
        id: client.id, type: 'client', title: client.name,
        subtitle: 'Cliente cadastrado', date: client.created_at || client.created_date,
      })),
    ];
    return items
      .filter(item => !!item.date)
      .sort((a, b) => new Date(b.date) - new Date(a.date))
      .slice(0, 7);
  }, [documents, visibleCases, clients]);

  const recentCases = visibleCases.slice(0, 3);

  const greeting = () => {
    const h = new Date().getHours();
    if (h < 12) return 'Bom dia';
    if (h < 18) return 'Boa tarde';
    return 'Boa noite';
  };

  if (loadingDocs || loadingClients || loadingCases) {
    return (
      <div className="space-y-6">
        <Skeleton className="h-10 w-64" />
        <div className="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-4 gap-4">
          {Array(4).fill(0).map((_, i) => <Skeleton key={i} className="h-28 rounded-xl" />)}
        </div>
        <div className="grid grid-cols-1 lg:grid-cols-3 gap-4">
          {Array(3).fill(0).map((_, i) => <Skeleton key={i} className="h-56 rounded-xl" />)}
        </div>
      </div>
    );
  }

  return (
    <div className="space-y-8">
      {/* Header */}
      <div className="flex flex-col sm:flex-row sm:items-end justify-between gap-3">
        <div>
          <h1 className="font-heading text-2xl md:text-3xl font-bold text-foreground">
            {greeting()}{currentUser?.full_name ? `, ${currentUser.full_name.split(' ')[0]}` : ''}
          </h1>
          <p className="text-muted-foreground mt-1">
            {format(new Date(), "EEEE, dd 'de' MMMM 'de' yyyy", { locale: ptBR })}
          </p>
        </div>
        <p className="text-xs text-muted-foreground flex items-center gap-1.5">
          <Shield className="h-3.5 w-3.5 text-primary/60" />
          Painel do escritório · dados isolados por empresa
        </p>
      </div>

      {/* Controladoria */}
      <div className="space-y-3">
        <div className="flex items-center justify-between">
          <h2 className="font-heading text-lg font-semibold">Controladoria</h2>
          <button onClick={() => navigate('/deadlines')} className="text-sm text-primary hover:underline font-medium">
            Ver prazos →
          </button>
        </div>
        <DeadlineAlerts deadlines={deadlines} />
        <DjenPendingCard />
      </div>

      {/* KPIs */}
      <div className="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-4 gap-4">
        <StatsCard title="Clientes Ativos" value={stats.activeClients} icon={Users} trend={`${clients.length} cadastrados no total`} />
        <StatsCard title="Casos Ativos" value={stats.activeCases} icon={Scale} trend={`${visibleCases.length} casos acessíveis`} />
        <StatsCard title="Documentos no Cofre" value={stats.documents} icon={FileText} trend="Respeitando seu nível de acesso" />
        <div
          className={canManageProfessionalContent ? 'cursor-pointer' : ''}
          onClick={() => canManageProfessionalContent && navigate('/approvals')}
        >
          <StatsCard title="Aprovações Pendentes" value={stats.pendingApprovals} icon={ClipboardCheck} trend="Aguardando revisão" />
        </div>
      </div>

      {/* Relacionamento com o cliente */}
      {(canAccessCrm || canAccessProfessional) && (
        <div className="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-3 gap-4">
          {canAccessCrm && <CrmPipelineCard />}
          {canAccessProfessional && <PendingClientUploadsCard />}
          {canAccessMinutas && <ContractAlertsCard />}
        </div>
      )}

      {/* Resumo financeiro do mês */}
      {canManageFinance && <FinanceSummaryCard />}

      {/* Charts row */}
      <div className="grid grid-cols-1 lg:grid-cols-3 gap-4">
        <CasesByAreaCard cases={visibleCases} />
        <DocumentsByCategoryCard documents={documents} />
        <ExpiringDocumentsCard documents={documents} onSelect={setSelectedDoc} />
      </div>

      {/* Activity + recent cases */}
      <div className="grid grid-cols-1 lg:grid-cols-2 gap-4">
        <RecentActivityCard items={activity} />
        <div className="space-y-3">
          <div className="flex items-center justify-between">
            <h2 className="font-heading text-lg font-semibold">Casos Recentes</h2>
            <button onClick={() => navigate('/cases')} className="text-sm text-primary hover:underline font-medium">
              Ver todos →
            </button>
          </div>
          {recentCases.length === 0 ? (
            <div className="py-12 text-center bg-card rounded-xl border">
              <Scale className="h-9 w-9 text-muted-foreground/25 mx-auto mb-2" />
              <p className="text-sm text-muted-foreground">Nenhum caso cadastrado ainda</p>
            </div>
          ) : (
            <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
              {recentCases.map(item => <LegalCaseCard key={item.id} legalCase={item} />)}
            </div>
          )}
        </div>
      </div>

      {/* Access denied notices */}
      {(hiddenCount.confidencial > 0 || hiddenCount.restrito > 0) && (
        <div className="space-y-2">
          {hiddenCount.confidencial > 0 && <AccessDeniedCard count={hiddenCount.confidencial} level="confidencial" />}
          {hiddenCount.restrito > 0 && <AccessDeniedCard count={hiddenCount.restrito} level="restrito" />}
        </div>
      )}

      <DocumentDetail
        document={selectedDoc}
        open={!!selectedDoc}
        onClose={() => setSelectedDoc(null)}
        onEdit={(doc) => navigate(`/upload?edit=${doc.id}`)}
      />
    </div>
  );
}
