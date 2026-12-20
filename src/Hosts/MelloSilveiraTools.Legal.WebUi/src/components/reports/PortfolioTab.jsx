import React, { useMemo } from 'react';
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card';
import { Button } from '@/components/ui/button';
import { Badge } from '@/components/ui/badge';
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table';
import {
  BarChart, Bar, XAxis, YAxis, CartesianGrid, Tooltip as ChartTooltip,
  ResponsiveContainer, PieChart, Pie, Cell, Legend,
} from 'recharts';
import { Briefcase, Download, Printer, Scale, ShieldAlert, TrendingUp } from 'lucide-react';
import { format } from 'date-fns';
import ReportKpi from './ReportKpi';
import ReportPrintSheet from './ReportPrintSheet';
import { OUTCOME_STATUS, RISK_LEVELS, computePortfolio } from '@/lib/reports';
import { formatCurrency } from '@/lib/legalLabels';
import { downloadCSV, toCSV } from '@/lib/finance';
import { cn } from '@/lib/utils';

export default function PortfolioTab({ cases, filtersLabel }) {
  const summary = useMemo(() => computePortfolio(cases), [cases]);
  const rows = useMemo(
    () => [...cases].sort((a, b) => (Number(b.provisioned_value) || 0) - (Number(a.provisioned_value) || 0)),
    [cases]
  );

  const exportCsv = () => {
    const content = toCSV(
      rows.map(item => [
        item.client_name || '',
        item.cnj_number || '',
        item.practice_area || '',
        Number(item.case_value) || 0,
        RISK_LEVELS[item.risk_level || 'nao_avaliado']?.label || '',
        Number(item.provisioned_value) || 0,
        OUTCOME_STATUS[item.outcome_status || 'em_andamento']?.label || '',
        item.status || '',
      ]),
      ['Cliente', 'CNJ', 'Área', 'Valor da causa', 'Risco', 'Provisionado', 'Resultado', 'Situação']
    );
    downloadCSV(`provisionamento-${format(new Date(), 'yyyy-MM-dd')}.csv`, content);
  };

  const riskData = summary.byRisk.filter(item => item.value > 0);

  return (
    <div className="space-y-4">
      <div className="grid grid-cols-1 sm:grid-cols-2 xl:grid-cols-4 gap-3">
        <ReportKpi label="Processos ativos" value={summary.activeCount} hint={`${cases.length} casos na carteira filtrada`} icon={Briefcase} />
        <ReportKpi label="Valor total das causas" value={formatCurrency(summary.totalValue)} icon={Scale} />
        <ReportKpi
          label="Total provisionado"
          value={formatCurrency(summary.totalProvisioned)}
          hint={`Provável ${formatCurrency(summary.provisioned.provavel)} · Possível ${formatCurrency(summary.provisioned.possivel)} · Remoto ${formatCurrency(summary.provisioned.remoto)}`}
          icon={ShieldAlert}
          tone="warning"
        />
        <ReportKpi
          label="Êxito / acordos"
          value={`${summary.successRate}%`}
          hint={`${summary.successCount} de ${summary.closedCount} encerrados`}
          icon={TrendingUp}
          tone="positive"
        />
      </div>

      <div className="grid grid-cols-1 lg:grid-cols-2 gap-4">
        <Card>
          <CardHeader className="pb-2"><CardTitle className="font-heading text-sm">Processos por área de atuação</CardTitle></CardHeader>
          <CardContent className="pt-0">
            <ResponsiveContainer width="100%" height={240}>
              <BarChart data={summary.byArea}>
                <CartesianGrid strokeDasharray="3 3" vertical={false} stroke="hsl(var(--border))" />
                <XAxis dataKey="area" tick={{ fontSize: 10 }} interval={0} angle={-15} textAnchor="end" height={50} />
                <YAxis allowDecimals={false} tick={{ fontSize: 10 }} />
                <ChartTooltip formatter={(value) => [`${value} processos`, 'Quantidade']} />
                <Bar dataKey="count" fill="hsl(var(--primary))" radius={[4, 4, 0, 0]} />
              </BarChart>
            </ResponsiveContainer>
          </CardContent>
        </Card>

        <Card>
          <CardHeader className="pb-2"><CardTitle className="font-heading text-sm">Valor provisionado por classificação de risco</CardTitle></CardHeader>
          <CardContent className="pt-0">
            {riskData.length === 0 ? (
              <p className="text-sm text-muted-foreground py-16 text-center">Nenhum valor provisionado registrado.</p>
            ) : (
              <ResponsiveContainer width="100%" height={240}>
                <PieChart>
                  <Pie data={riskData} dataKey="value" nameKey="label" innerRadius={50} outerRadius={85} paddingAngle={2}>
                    {riskData.map(item => (
                      <Cell key={item.key} fill={RISK_LEVELS[item.key].chart} />
                    ))}
                  </Pie>
                  <ChartTooltip formatter={(value) => formatCurrency(value)} />
                  <Legend formatter={(value) => <span className="text-xs">{value}</span>} />
                </PieChart>
              </ResponsiveContainer>
            )}
          </CardContent>
        </Card>
      </div>

      <Card>
        <CardHeader className="pb-3 flex flex-row items-center justify-between gap-2 space-y-0">
          <CardTitle className="font-heading text-sm">Tabela de provisionamento</CardTitle>
          <div className="flex gap-2">
            <Button size="sm" variant="outline" onClick={exportCsv}>
              <Download className="h-3.5 w-3.5 mr-1.5" /> Exportar CSV
            </Button>
            <Button size="sm" onClick={() => window.print()}>
              <Printer className="h-3.5 w-3.5 mr-1.5" /> Imprimir / PDF
            </Button>
          </div>
        </CardHeader>
        <CardContent className="pt-0 overflow-x-auto">
          <Table>
            <TableHeader>
              <TableRow>
                <TableHead>Cliente</TableHead>
                <TableHead>CNJ</TableHead>
                <TableHead>Área</TableHead>
                <TableHead className="text-right">Valor da causa</TableHead>
                <TableHead>Risco</TableHead>
                <TableHead className="text-right">Provisionado</TableHead>
                <TableHead>Resultado</TableHead>
              </TableRow>
            </TableHeader>
            <TableBody>
              {rows.length === 0 ? (
                <TableRow>
                  <TableCell colSpan={7} className="text-center text-sm text-muted-foreground py-10">
                    Nenhum processo com os filtros selecionados.
                  </TableCell>
                </TableRow>
              ) : rows.map(item => {
                const risk = RISK_LEVELS[item.risk_level || 'nao_avaliado'];
                const outcome = OUTCOME_STATUS[item.outcome_status || 'em_andamento'];
                return (
                  <TableRow key={item.id}>
                    <TableCell className="text-sm font-medium max-w-[200px] truncate">{item.client_name || '—'}</TableCell>
                    <TableCell className="text-xs font-mono text-muted-foreground">{item.cnj_number || '—'}</TableCell>
                    <TableCell className="text-xs">{item.practice_area || '—'}</TableCell>
                    <TableCell className="text-right text-sm">{formatCurrency(Number(item.case_value) || 0)}</TableCell>
                    <TableCell>
                      <Badge variant="outline" className={cn('text-[10px] border', risk.className)}>{risk.label}</Badge>
                    </TableCell>
                    <TableCell className="text-right text-sm font-medium">
                      {item.provisioned_value ? formatCurrency(Number(item.provisioned_value)) : '—'}
                    </TableCell>
                    <TableCell>
                      <Badge variant="outline" className={cn('text-[10px] border', outcome.className)}>{outcome.label}</Badge>
                    </TableCell>
                  </TableRow>
                );
              })}
            </TableBody>
          </Table>
        </CardContent>
      </Card>

      <ReportPrintSheet cases={rows} summary={summary} filtersLabel={filtersLabel} />
    </div>
  );
}
