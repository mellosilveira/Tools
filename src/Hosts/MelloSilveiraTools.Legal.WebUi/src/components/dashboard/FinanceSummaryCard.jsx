import React, { useMemo } from 'react';
import { apiClient } from '@/api/entityClient';
import { useQuery } from '@tanstack/react-query';
import { useNavigate } from 'react-router-dom';
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card';
import { ArrowUpRight, Wallet, AlertTriangle } from 'lucide-react';
import { effectiveStatus, formatBRL, isOpenTransaction, isRevenue, isWithinRange, monthRange } from '@/lib/finance';

export default function FinanceSummaryCard() {
  const navigate = useNavigate();

  const { data: transactions = [] } = useQuery({
    queryKey: ['financial-transactions'],
    queryFn: () => apiClient.entities.FinancialTransaction.list('-due_date', 500),
  });

  const summary = useMemo(() => {
    const range = monthRange();
    const received = transactions
      .filter(t => t.status === 'pago' && isWithinRange(t.paid_at, range) && isRevenue(t))
      .reduce((sum, t) => sum + (Number(t.amount) || 0), 0);
    const open = transactions
      .filter(t => isOpenTransaction(t) && isRevenue(t))
      .reduce((sum, t) => sum + (Number(t.amount) || 0), 0);
    const overdue = transactions
      .filter(t => effectiveStatus(t) === 'atrasado' && isRevenue(t))
      .reduce((sum, t) => sum + (Number(t.amount) || 0), 0);
    return { received, open, overdue };
  }, [transactions]);

  return (
    <Card>
      <CardHeader className="pb-3 flex flex-row items-center justify-between space-y-0">
        <CardTitle className="font-heading text-base flex items-center gap-2">
          <Wallet className="h-4 w-4 text-primary/70" /> Resumo Financeiro do Mês
        </CardTitle>
        <button onClick={() => navigate('/financeiro')} className="text-xs text-primary hover:underline font-medium">
          Abrir financeiro →
        </button>
      </CardHeader>
      <CardContent className="grid grid-cols-1 sm:grid-cols-3 gap-3">
        <div className="rounded-lg border bg-emerald-50/50 p-3">
          <p className="text-[10px] uppercase tracking-wider text-muted-foreground flex items-center gap-1">
            <ArrowUpRight className="h-3 w-3" /> Recebido
          </p>
          <p className="font-heading text-lg font-bold text-emerald-700">{formatBRL(summary.received)}</p>
        </div>
        <div className="rounded-lg border p-3">
          <p className="text-[10px] uppercase tracking-wider text-muted-foreground">A receber</p>
          <p className="font-heading text-lg font-bold">{formatBRL(summary.open)}</p>
        </div>
        <div className="rounded-lg border bg-red-50/40 p-3">
          <p className="text-[10px] uppercase tracking-wider text-muted-foreground flex items-center gap-1">
            <AlertTriangle className="h-3 w-3" /> Em atraso
          </p>
          <p className="font-heading text-lg font-bold text-red-600">{formatBRL(summary.overdue)}</p>
        </div>
      </CardContent>
    </Card>
  );
}
