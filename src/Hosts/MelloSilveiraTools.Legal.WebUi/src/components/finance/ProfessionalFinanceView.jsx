import React, { useMemo, useState } from 'react';
import { apiClient } from '@/api/entityClient';
import { useQuery } from '@tanstack/react-query';
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card';
import { Button } from '@/components/ui/button';
import { Badge } from '@/components/ui/badge';
import { Dialog, DialogContent, DialogHeader, DialogTitle } from '@/components/ui/dialog';
import { Clock, Receipt, Plus, Timer } from 'lucide-react';
import TimeEntryForm from './TimeEntryForm';
import TransactionForm from './TransactionForm';
import { BILLING_STATUS, TRANSACTION_TYPES, entryAmount, formatBRL, formatFinanceDate, formatHours, transactionStatus } from '@/lib/finance';
import { cn } from '@/lib/utils';

export default function ProfessionalFinanceView() {
  const [dialog, setDialog] = useState(null);

  const { data: entries = [], isLoading: loadingEntries } = useQuery({
    queryKey: ['time-entries'],
    queryFn: () => apiClient.entities.TimeEntry.list('-entry_date', 300),
  });

  const { data: transactions = [], isLoading: loadingTransactions } = useQuery({
    queryKey: ['financial-transactions'],
    queryFn: () => apiClient.entities.FinancialTransaction.list('-due_date', 300),
  });

  const totals = useMemo(() => {
    const pendingMinutes = entries
      .filter(entry => entry.billing_status === 'nao_faturado' && entry.is_billable !== false)
      .reduce((sum, entry) => sum + (Number(entry.duration_minutes) || 0), 0);
    const pendingValue = entries
      .filter(entry => entry.billing_status === 'nao_faturado' && entry.is_billable !== false)
      .reduce((sum, entry) => sum + entryAmount(entry), 0);
    const costs = transactions
      .filter(item => item.transaction_type === 'despesa_custa_processual' && item.status !== 'cancelado')
      .reduce((sum, item) => sum + (Number(item.amount) || 0), 0);
    return { pendingMinutes, pendingValue, costs };
  }, [entries, transactions]);

  return (
    <div className="space-y-4">
      <div className="grid grid-cols-1 sm:grid-cols-3 gap-3">
        <Card className="p-4">
          <p className="text-[10px] uppercase tracking-wider text-muted-foreground flex items-center gap-1"><Timer className="h-3 w-3" /> Minhas horas não faturadas</p>
          <p className="font-heading text-xl font-bold mt-1">{formatHours(totals.pendingMinutes)}</p>
          <p className="text-[11px] text-muted-foreground">{formatBRL(totals.pendingValue)}</p>
        </Card>
        <Card className="p-4">
          <p className="text-[10px] uppercase tracking-wider text-muted-foreground flex items-center gap-1"><Clock className="h-3 w-3" /> Meus apontamentos</p>
          <p className="font-heading text-xl font-bold mt-1">{entries.length}</p>
          <p className="text-[11px] text-muted-foreground">Somente os seus registros</p>
        </Card>
        <Card className="p-4">
          <p className="text-[10px] uppercase tracking-wider text-muted-foreground flex items-center gap-1"><Receipt className="h-3 w-3" /> Custas lançadas</p>
          <p className="font-heading text-xl font-bold mt-1">{formatBRL(totals.costs)}</p>
          <p className="text-[11px] text-muted-foreground">Custas dos seus casos</p>
        </Card>
      </div>

      <div className="flex flex-wrap gap-2">
        <Button size="sm" onClick={() => setDialog('hora')}>
          <Plus className="h-3.5 w-3.5 mr-1.5" /> Apontar hora
        </Button>
        <Button size="sm" variant="outline" onClick={() => setDialog('custa')}>
          <Receipt className="h-3.5 w-3.5 mr-1.5" /> Lançar custa
        </Button>
      </div>

      <Card>
        <CardHeader className="pb-3"><CardTitle className="font-heading text-base">Meus apontamentos de horas</CardTitle></CardHeader>
        <CardContent className="p-0 overflow-x-auto">
          {loadingEntries ? (
            <p className="py-10 text-center text-sm text-muted-foreground">Carregando...</p>
          ) : entries.length === 0 ? (
            <p className="py-10 text-center text-sm text-muted-foreground">Nenhum apontamento registrado</p>
          ) : (
            <table className="w-full text-sm min-w-[640px]">
              <thead className="bg-muted/40 text-[11px] uppercase tracking-wider text-muted-foreground">
                <tr>
                  <th className="text-left px-4 py-2.5 font-medium">Data</th>
                  <th className="text-left px-4 py-2.5 font-medium">Processo</th>
                  <th className="text-left px-4 py-2.5 font-medium">Descrição</th>
                  <th className="text-right px-4 py-2.5 font-medium">Duração</th>
                  <th className="text-right px-4 py-2.5 font-medium">Valor</th>
                  <th className="text-left px-4 py-2.5 font-medium">Faturamento</th>
                </tr>
              </thead>
              <tbody className="divide-y">
                {entries.map(entry => {
                  const status = BILLING_STATUS[entry.billing_status] || BILLING_STATUS.nao_faturado;
                  return (
                    <tr key={entry.id} className="hover:bg-muted/20">
                      <td className="px-4 py-2.5 whitespace-nowrap text-muted-foreground">{formatFinanceDate(entry.entry_date)}</td>
                      <td className="px-4 py-2.5 truncate max-w-[180px]">{entry.case_title || '—'}</td>
                      <td className="px-4 py-2.5 truncate max-w-[240px]">{entry.description || '—'}</td>
                      <td className="px-4 py-2.5 text-right">{formatHours(entry.duration_minutes)}</td>
                      <td className="px-4 py-2.5 text-right font-medium">{formatBRL(entryAmount(entry))}</td>
                      <td className="px-4 py-2.5">
                        <Badge variant="outline" className={cn('text-[10px] border', status.className)}>{status.label}</Badge>
                      </td>
                    </tr>
                  );
                })}
              </tbody>
            </table>
          )}
        </CardContent>
      </Card>

      <Card>
        <CardHeader className="pb-3"><CardTitle className="font-heading text-base">Custas processuais que lancei</CardTitle></CardHeader>
        <CardContent className="p-0">
          {loadingTransactions ? (
            <p className="py-10 text-center text-sm text-muted-foreground">Carregando...</p>
          ) : transactions.length === 0 ? (
            <p className="py-10 text-center text-sm text-muted-foreground">Nenhuma custa lançada</p>
          ) : (
            <div className="divide-y">
              {transactions.map(transaction => {
                const status = transactionStatus(transaction);
                return (
                  <div key={transaction.id} className="flex items-center gap-3 px-4 py-2.5">
                    <div className="min-w-0 flex-1">
                      <p className="text-sm truncate">{transaction.description}</p>
                      <p className="text-[11px] text-muted-foreground">
                        {TRANSACTION_TYPES[transaction.transaction_type]?.label} · {transaction.case_title || 'Sem caso'} · {formatFinanceDate(transaction.due_date)}
                      </p>
                    </div>
                    <span className="text-sm font-semibold whitespace-nowrap">{formatBRL(transaction.amount)}</span>
                    <Badge variant="outline" className={cn('text-[10px] border', status.className)}>{status.label}</Badge>
                  </div>
                );
              })}
            </div>
          )}
        </CardContent>
      </Card>

      <Dialog open={!!dialog} onOpenChange={(open) => { if (!open) setDialog(null); }}>
        <DialogContent className="max-w-2xl max-h-[90vh] overflow-y-auto">
          <DialogHeader>
            <DialogTitle className="font-heading">{dialog === 'custa' ? 'Lançar custa processual' : 'Apontar horas'}</DialogTitle>
          </DialogHeader>
          {dialog === 'custa' ? (
            <TransactionForm
              defaults={{ transaction_type: 'despesa_custa_processual', category: 'Custas Judiciais', is_reimbursable: true }}
              lockType
              onDone={() => setDialog(null)}
              onCancel={() => setDialog(null)}
            />
          ) : (
            <TimeEntryForm onDone={() => setDialog(null)} onCancel={() => setDialog(null)} />
          )}
        </DialogContent>
      </Dialog>
    </div>
  );
}
