import React, { useState } from 'react';
import { apiClient } from '@/api/entityClient';
import { useQuery } from '@tanstack/react-query';
import { Navigate } from 'react-router-dom';
import { Button } from '@/components/ui/button';
import { Tabs, TabsContent, TabsList, TabsTrigger } from '@/components/ui/tabs';
import { Dialog, DialogContent, DialogHeader, DialogTitle } from '@/components/ui/dialog';
import { Skeleton } from '@/components/ui/skeleton';
import { Plus, Wallet } from 'lucide-react';
import BackHeader from '@/components/layout/BackHeader';
import { useAccessControl } from '@/hooks/useAccessControl';
import FinanceOverview from '@/components/finance/FinanceOverview';
import TransactionTable from '@/components/finance/TransactionTable';
import AgreementList from '@/components/finance/AgreementList';
import TimesheetPanel from '@/components/finance/TimesheetPanel';
import TransactionForm from '@/components/finance/TransactionForm';
import ProfessionalFinanceView from '@/components/finance/ProfessionalFinanceView';
import ReconciliationPanel from '@/components/finance/ReconciliationPanel';

export default function Financeiro() {
  const { canAccessFinance, canManageFinance, isLoading: loadingAccess } = useAccessControl();
  const [createOpen, setCreateOpen] = useState(false);

  const { data: transactions = [], isLoading: loadingTransactions } = useQuery({
    queryKey: ['financial-transactions'],
    queryFn: () => apiClient.entities.FinancialTransaction.list('-due_date', 500),
    enabled: canAccessFinance,
  });

  const { data: entries = [], isLoading: loadingEntries } = useQuery({
    queryKey: ['time-entries'],
    queryFn: () => apiClient.entities.TimeEntry.list('-entry_date', 500),
    enabled: canAccessFinance,
  });

  const { data: agreements = [] } = useQuery({
    queryKey: ['fee-agreements'],
    queryFn: () => apiClient.entities.FeeAgreement.list('-created_date', 200),
    enabled: canManageFinance,
  });

  if (loadingAccess) {
    return (
      <div className="space-y-4">
        <Skeleton className="h-10 w-48" />
        <Skeleton className="h-28 rounded-xl" />
        <Skeleton className="h-64 rounded-xl" />
      </div>
    );
  }

  if (!canAccessFinance) return <Navigate to="/" replace />;

  return (
    <div className="space-y-6">
      <BackHeader title="Financeiro" backPath="/" />

      <div className="flex flex-col sm:flex-row sm:items-end justify-between gap-3">
        <div>
          <h1 className="font-heading text-2xl font-bold flex items-center gap-2">
            <Wallet className="h-5 w-5 text-primary/70" /> Gestão Financeira
          </h1>
          <p className="text-sm text-muted-foreground mt-1">
            {canManageFinance
              ? 'Honorários, custas reembolsáveis, fluxo de caixa e timesheet'
              : 'Seus apontamentos de horas e custas processuais'}
          </p>
        </div>
        {canManageFinance && (
          <Button onClick={() => setCreateOpen(true)}>
            <Plus className="h-4 w-4 mr-2" /> Novo lançamento
          </Button>
        )}
      </div>

      {!canManageFinance ? (
        <ProfessionalFinanceView />
      ) : loadingTransactions || loadingEntries ? (
        <div className="space-y-4">
          <div className="grid grid-cols-1 sm:grid-cols-3 gap-3">
            {Array(6).fill(0).map((_, index) => <Skeleton key={index} className="h-24 rounded-xl" />)}
          </div>
          <Skeleton className="h-72 rounded-xl" />
        </div>
      ) : (
        <Tabs defaultValue="visao">
          <TabsList className="w-full justify-start overflow-x-auto">
            <TabsTrigger value="visao">Visão Geral</TabsTrigger>
            <TabsTrigger value="lancamentos">Lançamentos</TabsTrigger>
            <TabsTrigger value="contratos">Contratos</TabsTrigger>
            <TabsTrigger value="timesheet">Timesheet</TabsTrigger>
            <TabsTrigger value="conciliacao">Conciliação &amp; Cobranças</TabsTrigger>
          </TabsList>

          <TabsContent value="visao" className="mt-4">
            <FinanceOverview transactions={transactions} timeEntries={entries} />
          </TabsContent>

          <TabsContent value="lancamentos" className="mt-4">
            <TransactionTable transactions={transactions} />
          </TabsContent>

          <TabsContent value="contratos" className="mt-4">
            <AgreementList agreements={agreements} transactions={transactions} />
          </TabsContent>

          <TabsContent value="timesheet" className="mt-4">
            <TimesheetPanel entries={entries} canManage={canManageFinance} />
          </TabsContent>

          <TabsContent value="conciliacao" className="mt-4">
            <ReconciliationPanel transactions={transactions} agreements={agreements} />
          </TabsContent>
        </Tabs>
      )}

      <Dialog open={createOpen} onOpenChange={setCreateOpen}>
        <DialogContent className="max-w-2xl max-h-[90vh] overflow-y-auto">
          <DialogHeader><DialogTitle className="font-heading">Novo lançamento financeiro</DialogTitle></DialogHeader>
          <TransactionForm onDone={() => setCreateOpen(false)} onCancel={() => setCreateOpen(false)} />
        </DialogContent>
      </Dialog>
    </div>
  );
}
