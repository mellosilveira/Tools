import React, { useMemo, useState } from 'react';
import { apiClient } from '@/api/entityClient';
import { useQuery } from '@tanstack/react-query';
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card';
import { Button } from '@/components/ui/button';
import { Badge } from '@/components/ui/badge';
import { Dialog, DialogContent, DialogHeader, DialogTitle } from '@/components/ui/dialog';
import { FileSignature, Plus, Receipt, Clock, Wallet } from 'lucide-react';
import TransactionForm from './TransactionForm';
import TimeEntryForm from './TimeEntryForm';
import { useAccessControl } from '@/hooks/useAccessControl';
import {
  AGREEMENT_STATUS, BILLING_MODELS, BILLING_STATUS, TRANSACTION_TYPES, entryAmount,
  formatBRL, formatFinanceDate, formatHours, isRevenue, transactionStatus,
} from '@/lib/finance';
import { cn } from '@/lib/utils';

export default function CaseFinanceTab({ legalCase }) {
  const [dialog, setDialog] = useState(null);
  const { canManageFinance } = useAccessControl();

  const { data: transactions = [] } = useQuery({
    queryKey: ['financial-transactions'],
    queryFn: () => apiClient.entities.FinancialTransaction.list('-due_date', 500),
  });

  const { data: entries = [] } = useQuery({
    queryKey: ['time-entries'],
    queryFn: () => apiClient.entities.TimeEntry.list('-entry_date', 500),
  });

  const { data: agreements = [] } = useQuery({
    queryKey: ['fee-agreements'],
    queryFn: () => apiClient.entities.FeeAgreement.list('-created_date', 200),
  });

  const caseTransactions = useMemo(
    () => transactions.filter(item => item.case_id === legalCase.id),
    [transactions, legalCase.id]
  );

  const caseEntries = useMemo(
    () => entries.filter(item => item.case_id === legalCase.id),
    [entries, legalCase.id]
  );

  const caseAgreements = useMemo(
    () => agreements.filter(item => item.case_id === legalCase.id),
    [agreements, legalCase.id]
  );

  const totals = useMemo(() => {
    const active = caseTransactions.filter(item => item.status !== 'cancelado');
    const revenue = active.filter(isRevenue).reduce((sum, item) => sum + (Number(item.amount) || 0), 0);
    const costs = active.filter(item => !isRevenue(item)).reduce((sum, item) => sum + (Number(item.amount) || 0), 0);
    const open = active.filter(item => ['pendente', 'atrasado'].includes(item.status) && isRevenue(item))
      .reduce((sum, item) => sum + (Number(item.amount) || 0), 0);
    const hours = caseEntries.reduce((sum, item) => sum + (Number(item.duration_minutes) || 0), 0);
    const hoursValue = caseEntries.reduce((sum, item) => sum + entryAmount(item), 0);
    return { revenue, costs, margin: revenue - costs, open, hours, hoursValue };
  }, [caseTransactions, caseEntries]);

  const defaults = {
    client_id: legalCase.client_id || '',
    client_name: legalCase.client_name || '',
    case_id: legalCase.id,
    case_title: legalCase.title,
  };

  return (
    <div className="space-y-4">
      <div className="grid grid-cols-2 lg:grid-cols-4 gap-3">
        {[
          { label: 'Receitas do caso', value: formatBRL(totals.revenue), tone: 'text-emerald-700' },
          { label: 'Custas e despesas', value: formatBRL(totals.costs), tone: 'text-amber-700' },
          { label: 'Margem (receitas − custas)', value: formatBRL(totals.margin), tone: totals.margin >= 0 ? 'text-emerald-700' : 'text-red-700' },
          { label: 'Horas apontadas', value: `${formatHours(totals.hours)} · ${formatBRL(totals.hoursValue)}`, tone: 'text-foreground' },
        ].map(({ label, value, tone }) => (
          <Card key={label} className="p-3">
            <p className="text-[10px] uppercase tracking-wider text-muted-foreground">{label}</p>
            <p className={cn('font-heading text-base font-bold mt-1', tone)}>{value}</p>
          </Card>
        ))}
      </div>

      <div className="flex flex-wrap gap-2">
        {canManageFinance && (
          <Button size="sm" onClick={() => setDialog('honorario')}>
            <Plus className="h-3.5 w-3.5 mr-1.5" /> Honorário
          </Button>
        )}
        <Button size="sm" variant="outline" onClick={() => setDialog('custa')}>
          <Receipt className="h-3.5 w-3.5 mr-1.5" /> Custa
        </Button>
        <Button size="sm" variant="outline" onClick={() => setDialog('hora')}>
          <Clock className="h-3.5 w-3.5 mr-1.5" /> Apontar Hora
        </Button>
      </div>

      <Card>
        <CardHeader className="pb-3">
          <CardTitle className="font-heading text-base flex items-center gap-2">
            <FileSignature className="h-4 w-4 text-primary/70" /> Contratos de honorários
          </CardTitle>
        </CardHeader>
        <CardContent className="pt-0">
          {caseAgreements.length === 0 ? (
            <p className="text-sm text-muted-foreground py-4">Nenhum contrato vinculado a este caso</p>
          ) : (
            <div className="divide-y">
              {caseAgreements.map(agreement => {
                const status = AGREEMENT_STATUS[agreement.status] || AGREEMENT_STATUS.ativo;
                return (
                  <div key={agreement.id} className="flex items-center gap-3 py-2.5">
                    <div className="min-w-0 flex-1">
                      <p className="text-sm font-medium truncate">{agreement.title}</p>
                      <p className="text-[11px] text-muted-foreground">{BILLING_MODELS[agreement.billing_model]}</p>
                    </div>
                    <span className="text-sm font-semibold">{formatBRL(agreement.total_value)}</span>
                    <Badge variant="outline" className={cn('text-[10px] border', status.className)}>{status.label}</Badge>
                  </div>
                );
              })}
            </div>
          )}
        </CardContent>
      </Card>

      <div className="grid grid-cols-1 lg:grid-cols-2 gap-4">
        <Card>
          <CardHeader className="pb-3">
            <CardTitle className="font-heading text-base flex items-center gap-2">
              <Wallet className="h-4 w-4 text-primary/70" /> Receitas, custas e reembolsos
            </CardTitle>
          </CardHeader>
          <CardContent className="pt-0">
            {caseTransactions.length === 0 ? (
              <p className="text-sm text-muted-foreground py-4">Nenhum lançamento financeiro</p>
            ) : (
              <div className="divide-y">
                {caseTransactions.slice(0, 10).map(transaction => {
                  const status = transactionStatus(transaction);
                  const revenue = isRevenue(transaction);
                  return (
                    <div key={transaction.id} className="flex items-center gap-3 py-2.5">
                      <div className="min-w-0 flex-1">
                        <p className="text-sm truncate">{transaction.description}</p>
                        <p className="text-[11px] text-muted-foreground">
                          {TRANSACTION_TYPES[transaction.transaction_type]?.label} · {formatFinanceDate(transaction.due_date)}
                        </p>
                      </div>
                      <span className={cn('text-sm font-semibold whitespace-nowrap', revenue ? 'text-emerald-700' : 'text-amber-700')}>
                        {revenue ? '+' : '−'} {formatBRL(transaction.amount)}
                      </span>
                      <Badge variant="outline" className={cn('text-[10px] border', status.className)}>{status.label}</Badge>
                    </div>
                  );
                })}
              </div>
            )}
          </CardContent>
        </Card>

        <Card>
          <CardHeader className="pb-3">
            <CardTitle className="font-heading text-base flex items-center gap-2">
              <Clock className="h-4 w-4 text-primary/70" /> Horas apontadas
            </CardTitle>
          </CardHeader>
          <CardContent className="pt-0">
            {caseEntries.length === 0 ? (
              <p className="text-sm text-muted-foreground py-4">Nenhuma hora apontada neste caso</p>
            ) : (
              <div className="divide-y">
                {caseEntries.slice(0, 10).map(entry => {
                  const status = BILLING_STATUS[entry.billing_status] || BILLING_STATUS.nao_faturado;
                  return (
                    <div key={entry.id} className="flex items-center gap-3 py-2.5">
                      <div className="min-w-0 flex-1">
                        <p className="text-sm truncate">{entry.description || 'Apontamento'}</p>
                        <p className="text-[11px] text-muted-foreground">{entry.user_name} · {formatFinanceDate(entry.entry_date)}</p>
                      </div>
                      <span className="text-sm whitespace-nowrap">{formatHours(entry.duration_minutes)}</span>
                      <Badge variant="outline" className={cn('text-[10px] border', status.className)}>{status.label}</Badge>
                    </div>
                  );
                })}
              </div>
            )}
          </CardContent>
        </Card>
      </div>

      <Dialog open={!!dialog} onOpenChange={(open) => { if (!open) setDialog(null); }}>
        <DialogContent className="max-w-2xl max-h-[90vh] overflow-y-auto">
          <DialogHeader>
            <DialogTitle className="font-heading">
              {dialog === 'hora' ? 'Apontar horas' : dialog === 'custa' ? 'Lançar custa processual' : 'Novo honorário'}
            </DialogTitle>
          </DialogHeader>
          {dialog === 'hora' ? (
            <TimeEntryForm defaults={defaults} onDone={() => setDialog(null)} onCancel={() => setDialog(null)} />
          ) : (
            <TransactionForm
              defaults={{
                ...defaults,
                transaction_type: dialog === 'custa' ? 'despesa_custa_processual' : 'receita_honorario',
                category: dialog === 'custa' ? 'Custas Judiciais' : 'Honorários Iniciais',
                is_reimbursable: dialog === 'custa',
              }}
              onDone={() => setDialog(null)}
              onCancel={() => setDialog(null)}
            />
          )}
        </DialogContent>
      </Dialog>
    </div>
  );
}
