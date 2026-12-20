import React, { useMemo } from 'react';
import { apiClient } from '@/api/entityClient';
import { useQuery } from '@tanstack/react-query';
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card';
import { Wallet } from 'lucide-react';
import { entryAmount, formatBRL, formatHours, isOpenTransaction, isRevenue } from '@/lib/finance';

export default function ClientFinanceSummary({ client }) {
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

  const summary = useMemo(() => {
    const clientTransactions = transactions.filter(item => item.client_id === client.id && item.status !== 'cancelado');
    const clientEntries = entries.filter(item => item.client_id === client.id);
    const clientAgreements = agreements.filter(item => item.client_id === client.id);

    const contracted = clientAgreements
      .filter(item => item.status !== 'encerrado')
      .reduce((sum, item) => sum + (Number(item.total_value) || 0), 0);
    const received = clientTransactions
      .filter(item => item.status === 'pago' && isRevenue(item))
      .reduce((sum, item) => sum + (Number(item.amount) || 0), 0);
    const open = clientTransactions
      .filter(item => isOpenTransaction(item) && isRevenue(item))
      .reduce((sum, item) => sum + (Number(item.amount) || 0), 0);
    const minutes = clientEntries.reduce((sum, item) => sum + (Number(item.duration_minutes) || 0), 0);
    const hoursValue = clientEntries.reduce((sum, item) => sum + entryAmount(item), 0);

    return { contracted, received, open, minutes, hoursValue, agreements: clientAgreements.length };
  }, [transactions, entries, agreements, client.id]);

  return (
    <Card>
      <CardHeader className="pb-3">
        <CardTitle className="font-heading text-base flex items-center gap-2">
          <Wallet className="h-4 w-4 text-primary/70" /> Resumo financeiro
        </CardTitle>
      </CardHeader>
      <CardContent className="grid grid-cols-2 lg:grid-cols-4 gap-4 text-sm">
        <div>
          <p className="text-[10px] uppercase tracking-wider text-muted-foreground">Contratado</p>
          <p className="font-heading text-lg font-bold">{formatBRL(summary.contracted)}</p>
          <p className="text-[11px] text-muted-foreground">{summary.agreements} contrato{summary.agreements !== 1 ? 's' : ''}</p>
        </div>
        <div>
          <p className="text-[10px] uppercase tracking-wider text-muted-foreground">Recebido</p>
          <p className="font-heading text-lg font-bold text-emerald-700">{formatBRL(summary.received)}</p>
        </div>
        <div>
          <p className="text-[10px] uppercase tracking-wider text-muted-foreground">A receber</p>
          <p className="font-heading text-lg font-bold">{formatBRL(summary.open)}</p>
        </div>
        <div>
          <p className="text-[10px] uppercase tracking-wider text-muted-foreground">Horas apontadas</p>
          <p className="font-heading text-lg font-bold">{formatHours(summary.minutes)}</p>
          <p className="text-[11px] text-muted-foreground">{formatBRL(summary.hoursValue)}</p>
        </div>
      </CardContent>
    </Card>
  );
}
