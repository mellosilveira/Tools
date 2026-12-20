import React, { useMemo, useState } from 'react';
import { apiClient } from '@/api/entityClient';
import { useQuery } from '@tanstack/react-query';
import { Tabs, TabsContent, TabsList, TabsTrigger } from '@/components/ui/tabs';
import { Skeleton } from '@/components/ui/skeleton';
import { BarChart3, Lock } from 'lucide-react';
import ReportFilters from '@/components/reports/ReportFilters';
import PortfolioTab from '@/components/reports/PortfolioTab';
import ProfitabilityTab from '@/components/reports/ProfitabilityTab';
import ProductivityTab from '@/components/reports/ProductivityTab';
import { useAccessControl } from '@/hooks/useAccessControl';
import { PERIOD_OPTIONS, buildRange } from '@/lib/reports';

const DEFAULT_FILTERS = { period: '12m', area: 'all', clientId: 'all', lawyerId: 'all' };

export default function RelatoriosBI() {
  const { canAccessReports, isLoading: isLoadingAccess } = useAccessControl();
  const [filters, setFilters] = useState(DEFAULT_FILTERS);

  const { data, isLoading } = useQuery({
    queryKey: ['reports-data'],
    queryFn: async () => {
      const [cases, clients, transactions, timeEntries, deadlines, tasks, publications] = await Promise.all([
        apiClient.entities.LegalCase.list('-created_date', 1000),
        apiClient.entities.Client.list('name', 500),
        apiClient.entities.FinancialTransaction.list('-created_date', 1000),
        apiClient.entities.TimeEntry.list('-created_date', 1000),
        apiClient.entities.LegalDeadline.list('-created_date', 1000),
        apiClient.entities.CaseTask.list('-created_at', 1000),
        apiClient.entities.OfficialPublication.list('-created_date', 500),
      ]);
      return { cases, clients, transactions, timeEntries, deadlines, tasks, publications };
    },
    enabled: canAccessReports,
  });

  const cases = data?.cases || [];
  const clients = data?.clients || [];

  const lawyers = useMemo(() => {
    const map = new Map();
    (data?.deadlines || []).forEach(item => {
      if (item.responsible_user_id) map.set(item.responsible_user_id, item.responsible_name || 'Advogado');
    });
    (data?.tasks || []).forEach(item => {
      if (item.assigned_user_id) map.set(item.assigned_user_id, item.assigned_user_name || 'Advogado');
    });
    (data?.timeEntries || []).forEach(item => {
      if (item.user_id) map.set(item.user_id, item.user_name || 'Advogado');
    });
    cases.forEach(item => {
      if (item.responsible_user_id && !map.has(item.responsible_user_id)) {
        map.set(item.responsible_user_id, 'Advogado responsável');
      }
    });
    return [...map.entries()].map(([id, name]) => ({ id, name })).sort((a, b) => a.name.localeCompare(b.name));
  }, [data, cases]);

  const range = useMemo(() => buildRange(filters.period), [filters.period]);

  const scope = useMemo(() => {
    const filteredCases = cases.filter(item => (
      (filters.area === 'all' || item.practice_area === filters.area)
      && (filters.clientId === 'all' || item.client_id === filters.clientId)
      && (filters.lawyerId === 'all' || item.responsible_user_id === filters.lawyerId)
    ));
    const caseIds = new Set(filteredCases.map(item => item.id));
    const narrow = filters.area !== 'all' || filters.clientId !== 'all' || filters.lawyerId !== 'all';
    const lawyerName = lawyers.find(item => item.id === filters.lawyerId)?.name;

    const matchCase = (record) => !narrow
      || (record.case_id && caseIds.has(record.case_id))
      || (filters.clientId !== 'all' && record.client_id === filters.clientId);
    const matchLawyer = (record) => filters.lawyerId === 'all'
      || [record.responsible_user_id, record.assigned_user_id, record.user_id].includes(filters.lawyerId);

    return {
      cases: filteredCases,
      transactions: (data?.transactions || []).filter(item => matchCase(item) && matchLawyer(item)),
      timeEntries: (data?.timeEntries || []).filter(item => (
        caseIds.has(item.case_id) || (filters.clientId !== 'all' && item.client_id === filters.clientId)
      ) && matchLawyer(item)),
      deadlines: (data?.deadlines || []).filter(item => matchCase(item) && matchLawyer(item)),
      tasks: (data?.tasks || []).filter(item => matchCase(item) && matchLawyer(item)),
      publications: (data?.publications || []).filter(item => (
        !narrow || (item.case_id && caseIds.has(item.case_id))
      ) && (filters.lawyerId === 'all' || item.lawyer_name === lawyerName)),
      range,
      clientId: filters.clientId === 'all' ? '' : filters.clientId,
    };
  }, [data, cases, filters, range, lawyers]);

  const filtersLabel = useMemo(() => {
    const period = PERIOD_OPTIONS.find(option => option.value === filters.period)?.label || '';
    const area = filters.area === 'all' ? 'Todas as áreas' : filters.area;
    const client = filters.clientId === 'all' ? 'Todos os clientes' : clients.find(item => item.id === filters.clientId)?.name || 'Cliente';
    const lawyer = filters.lawyerId === 'all' ? 'Todos os advogados' : lawyers.find(item => item.id === filters.lawyerId)?.name || 'Advogado';
    return `${period} · ${area} · ${client} · ${lawyer}`;
  }, [filters, clients, lawyers]);

  if (isLoadingAccess) {
    return (
      <div className="space-y-3">
        <Skeleton className="h-9 w-64" />
        <Skeleton className="h-16 rounded-xl" />
        <Skeleton className="h-72 rounded-xl" />
      </div>
    );
  }

  if (!canAccessReports) {
    return (
      <div className="py-24 text-center">
        <Lock className="h-10 w-10 text-muted-foreground/30 mx-auto mb-3" />
        <p className="font-heading text-lg font-semibold">Área restrita</p>
        <p className="text-sm text-muted-foreground mt-1">
          Relatórios gerenciais são acessíveis apenas a administradores e gerentes do escritório.
        </p>
      </div>
    );
  }

  return (
    <div className="space-y-5">
      <div>
        <h1 className="font-heading text-2xl font-bold flex items-center gap-2">
          <BarChart3 className="h-6 w-6 text-primary/70" /> Relatórios &amp; BI
        </h1>
        <p className="text-sm text-muted-foreground">
          Carteira, provisionamento de risco, rentabilidade e produtividade da equipe.
        </p>
      </div>

      <ReportFilters filters={filters} onChange={setFilters} clients={clients} lawyers={lawyers} />

      {isLoading ? (
        <div className="space-y-3">
          <div className="grid grid-cols-1 sm:grid-cols-2 xl:grid-cols-4 gap-3">
            <Skeleton className="h-24 rounded-xl" />
            <Skeleton className="h-24 rounded-xl" />
            <Skeleton className="h-24 rounded-xl" />
            <Skeleton className="h-24 rounded-xl" />
          </div>
          <Skeleton className="h-72 rounded-xl" />
        </div>
      ) : (
        <Tabs defaultValue="carteira">
          <TabsList className="w-full justify-start overflow-x-auto">
            <TabsTrigger value="carteira">Carteira &amp; Provisionamento</TabsTrigger>
            <TabsTrigger value="rentabilidade">Rentabilidade</TabsTrigger>
            <TabsTrigger value="produtividade">Produtividade &amp; SLA</TabsTrigger>
          </TabsList>

          <TabsContent value="carteira" className="mt-4">
            <PortfolioTab cases={scope.cases} filtersLabel={filtersLabel} />
          </TabsContent>

          <TabsContent value="rentabilidade" className="mt-4">
            <ProfitabilityTab scope={scope} />
          </TabsContent>

          <TabsContent value="produtividade" className="mt-4">
            <ProductivityTab scope={scope} />
          </TabsContent>
        </Tabs>
      )}
    </div>
  );
}
