import React, { useMemo, useState } from 'react';
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card';
import { Button } from '@/components/ui/button';
import { Badge } from '@/components/ui/badge';
import { CalendarClock, CircleCheck, ArrowUpRight, ArrowDownRight, Clock, Wallet, AlertTriangle, Landmark } from 'lucide-react';
import CashFlowChart from './CashFlowChart';
import PaymentDialog from './PaymentDialog';
import {
  entryAmount, formatBRL, formatFinanceDate, isOpenTransaction, isRevenue,
  isWithinRange, monthRange, transactionStatus, TRANSACTION_TYPES, effectiveStatus,
} from '@/lib/finance';
import { cn } from '@/lib/utils';

const KPI = ({ label, value, hint, icon: Icon, tone = 'text-primary' }) => (
  <Card className="p-4">
    <div className="flex items-start justify-between gap-2">
      <div className="min-w-0">
        <p className="text-[10px] uppercase tracking-wider text-muted-foreground">{label}</p>
        <p className="font-heading text-xl font-bold mt-1 truncate">{value}</p>
        {hint && <p className="text-[11px] text-muted-foreground mt-0.5 truncate">{hint}</p>}
      </div>
      <Icon className={cn('h-4 w-4 flex-shrink-0', tone)} />
    </div>
  </Card>
);

export default function FinanceOverview({ transactions = [], timeEntries = [] }) {
  const [paying, setPaying] = useState(null);
  const range = monthRange();

  const kpis = useMemo(() => {
    const received = transactions
      .filter(t => t.status === 'pago' && isWithinRange(t.paid_at, range) && isRevenue(t))
      .reduce((sum, t) => sum + (Number(t.amount) || 0), 0);

    const toReceive = transactions
      .filter(t => isOpenTransaction(t) && isRevenue(t))
      .reduce((sum, t) => sum + (Number(t.amount) || 0), 0);

    const overdue = transactions
      .filter(t => effectiveStatus(t) === 'atrasado' && isRevenue(t))
      .reduce((sum, t) => sum + (Number(t.amount) || 0), 0);

    const expenses = transactions
      .filter(t => !isRevenue(t) && t.status !== 'cancelado' && isWithinRange(t.status === 'pago' ? t.paid_at : t.due_date, range))
      .reduce((sum, t) => sum + (Number(t.amount) || 0), 0);

    const openHours = timeEntries
      .filter(entry => entry.billing_status === 'nao_faturado' && entry.is_billable !== false)
      .reduce((sum, entry) => sum + entryAmount(entry), 0);

    return { received, toReceive, overdue, expenses, net: received - expenses, openHours };
  }, [transactions, timeEntries]);

  const upcoming = useMemo(() => transactions
    .filter(isOpenTransaction)
    .sort((a, b) => new Date(a.due_date || 0) - new Date(b.due_date || 0))
    .slice(0, 8), [transactions]);

  return (
    <div className="space-y-4">
      <div className="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-3 gap-3">
        <KPI label="Recebido no mês" value={formatBRL(kpis.received)} hint="Baixas confirmadas" icon={ArrowUpRight} tone="text-emerald-600" />
        <KPI label="A receber" value={formatBRL(kpis.toReceive)} hint="Receitas em aberto" icon={Wallet} />
        <KPI label="Em atraso" value={formatBRL(kpis.overdue)} hint="Vencidos e não pagos" icon={AlertTriangle} tone="text-red-600" />
        <KPI label="Despesas e custas do mês" value={formatBRL(kpis.expenses)} hint="Previstas e pagas" icon={ArrowDownRight} tone="text-amber-600" />
        <KPI label="Saldo líquido do mês" value={formatBRL(kpis.net)} hint="Recebido − despesas" icon={Landmark} tone={kpis.net >= 0 ? 'text-emerald-600' : 'text-red-600'} />
        <KPI label="Horas faturáveis pendentes" value={formatBRL(kpis.openHours)} hint="Timesheet não faturado" icon={Clock} />
      </div>

      <CashFlowChart transactions={transactions} />

      <Card>
        <CardHeader className="pb-3">
          <CardTitle className="font-heading text-base flex items-center gap-2">
            <CalendarClock className="h-4 w-4 text-primary/70" /> Vencimentos próximos e atrasados
          </CardTitle>
        </CardHeader>
        <CardContent className="p-0">
          {upcoming.length === 0 ? (
            <p className="py-10 text-center text-sm text-muted-foreground">Nenhum lançamento em aberto</p>
          ) : (
            <div className="divide-y">
              {upcoming.map(transaction => {
                const status = transactionStatus(transaction);
                const revenue = isRevenue(transaction);
                return (
                  <div key={transaction.id} className="flex flex-wrap items-center gap-3 px-4 py-3">
                    <div className="min-w-0 flex-1">
                      <p className="text-sm font-medium truncate">{transaction.description}</p>
                      <p className="text-[11px] text-muted-foreground truncate">
                        {TRANSACTION_TYPES[transaction.transaction_type]?.label} · {transaction.client_name || 'Sem cliente'}
                        {transaction.case_title ? ` · ${transaction.case_title}` : ''}
                      </p>
                    </div>
                    <div className="text-right">
                      <p className={cn('text-sm font-semibold', revenue ? 'text-emerald-700' : 'text-amber-700')}>
                        {revenue ? '+' : '−'} {formatBRL(transaction.amount)}
                      </p>
                      <p className="text-[11px] text-muted-foreground">{formatFinanceDate(transaction.due_date)}</p>
                    </div>
                    <Badge variant="outline" className={cn('text-[10px] border', status.className)}>{status.label}</Badge>
                    <Button size="sm" variant="outline" onClick={() => setPaying(transaction)}>
                      <CircleCheck className="h-3.5 w-3.5 mr-1.5" /> Dar baixa
                    </Button>
                  </div>
                );
              })}
            </div>
          )}
        </CardContent>
      </Card>

      <PaymentDialog transaction={paying} open={!!paying} onClose={() => setPaying(null)} />
    </div>
  );
}
