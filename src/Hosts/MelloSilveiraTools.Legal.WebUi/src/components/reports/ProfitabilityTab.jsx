import React, { useMemo } from 'react';
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card';
import { Badge } from '@/components/ui/badge';
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table';
import { AlertTriangle, Clock, TrendingUp, Wallet } from 'lucide-react';
import ReportKpi from './ReportKpi';
import { computeProfitability } from '@/lib/reports';
import { formatCurrency } from '@/lib/legalLabels';
import { formatHours } from '@/lib/finance';
import { cn } from '@/lib/utils';

const money = (value) => formatCurrency(Number(value) || 0);

function RankingTable({ rows, firstColumn }) {
  return (
    <div className="overflow-x-auto">
      <Table>
        <TableHeader>
          <TableRow>
            <TableHead>{firstColumn}</TableHead>
            <TableHead className="text-right">Recebido</TableHead>
            <TableHead className="text-right">A receber</TableHead>
            <TableHead className="text-right">Custas</TableHead>
            <TableHead className="text-right">Líquido</TableHead>
            <TableHead className="text-right">Horas</TableHead>
            <TableHead className="text-right">R$/hora</TableHead>
          </TableRow>
        </TableHeader>
        <TableBody>
          {rows.length === 0 ? (
            <TableRow>
              <TableCell colSpan={7} className="text-center text-sm text-muted-foreground py-10">
                Sem movimento no período selecionado.
              </TableCell>
            </TableRow>
          ) : rows.map(row => (
            <TableRow key={row.key} className={cn(row.highEffort && 'bg-red-50/40')}>
              <TableCell className="text-sm font-medium max-w-[240px]">
                <div className="flex items-center gap-2">
                  <span className="truncate">{row.name}</span>
                  {row.highEffort && (
                    <Badge variant="outline" className="text-[10px] border-red-200 bg-red-50 text-red-700">alto esforço</Badge>
                  )}
                </div>
              </TableCell>
              <TableCell className="text-right text-sm text-emerald-700">{money(row.received)}</TableCell>
              <TableCell className="text-right text-sm">
                {money(row.receivable)}
                {row.overdue > 0 && <span className="block text-[10px] text-red-600">atrasado {money(row.overdue)}</span>}
              </TableCell>
              <TableCell className="text-right text-sm text-muted-foreground">{money(row.costs)}</TableCell>
              <TableCell className={cn('text-right text-sm font-semibold', row.net < 0 ? 'text-red-600' : 'text-foreground')}>
                {money(row.net)}
              </TableCell>
              <TableCell className="text-right text-sm">{formatHours(row.minutes)}</TableCell>
              <TableCell className="text-right text-sm">{row.hours > 0 ? money(row.hourly) : '—'}</TableCell>
            </TableRow>
          ))}
        </TableBody>
      </Table>
    </div>
  );
}

export default function ProfitabilityTab({ scope }) {
  const data = useMemo(() => computeProfitability(scope), [scope]);
  const totals = useMemo(() => data.clients.reduce((acc, row) => ({
    received: acc.received + row.received,
    receivable: acc.receivable + row.receivable,
    costs: acc.costs + row.costs,
    net: acc.net + row.net,
  }), { received: 0, receivable: 0, costs: 0, net: 0 }), [data.clients]);

  const alerts = data.clients.filter(row => row.highEffort);

  return (
    <div className="space-y-4">
      <div className="grid grid-cols-1 sm:grid-cols-2 xl:grid-cols-4 gap-3">
        <ReportKpi label="Receitas recebidas" value={money(totals.received)} icon={Wallet} tone="positive" />
        <ReportKpi label="A receber" value={money(totals.receivable)} icon={Clock} tone="warning" />
        <ReportKpi label="Custas processuais" value={money(totals.costs)} icon={TrendingUp} tone="danger" />
        <ReportKpi label="Resultado líquido" value={money(totals.net)} hint={`${formatHours(data.totalHours * 60)} apontadas`} icon={TrendingUp} tone={totals.net < 0 ? 'danger' : 'primary'} />
      </div>

      {alerts.length > 0 && (
        <Card className="border-amber-200 bg-amber-50/40">
          <CardContent className="p-4 space-y-1">
            <p className="text-sm font-semibold flex items-center gap-2 text-amber-800">
              <AlertTriangle className="h-4 w-4" /> {alerts.length} cliente(s) com alto esforço e baixa receita
            </p>
            <p className="text-xs text-amber-700">
              {alerts.slice(0, 6).map(row => row.name).join(' · ')}
              {alerts.length > 6 ? ` · +${alerts.length - 6}` : ''}
            </p>
            <p className="text-[11px] text-amber-700/80">
              Critério: 20h ou mais apontadas no período com resultado líquido negativo ou valores em atraso.
            </p>
          </CardContent>
        </Card>
      )}

      <Card>
        <CardHeader className="pb-3"><CardTitle className="font-heading text-sm">Ranking por cliente (receita líquida)</CardTitle></CardHeader>
        <CardContent className="pt-0">
          <RankingTable rows={data.clients} firstColumn="Cliente" />
        </CardContent>
      </Card>

      <Card>
        <CardHeader className="pb-3"><CardTitle className="font-heading text-sm">Ranking por processo</CardTitle></CardHeader>
        <CardContent className="pt-0">
          <RankingTable rows={data.cases.slice(0, 20)} firstColumn="Processo" />
        </CardContent>
      </Card>
    </div>
  );
}
