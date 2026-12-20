import React, { useMemo } from 'react';
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card';
import { Badge } from '@/components/ui/badge';
import { Progress } from '@/components/ui/progress';
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table';
import { CheckCircle2, Clock, Gavel, Inbox } from 'lucide-react';
import ReportKpi from './ReportKpi';
import { computeProductivity } from '@/lib/reports';
import { formatHours } from '@/lib/finance';
import { cn } from '@/lib/utils';

export default function ProductivityTab({ scope }) {
  const { rows, totals } = useMemo(() => computeProductivity(scope), [scope]);

  return (
    <div className="space-y-4">
      <div className="grid grid-cols-1 sm:grid-cols-2 xl:grid-cols-4 gap-3">
        <ReportKpi label="SLA de prazos" value={`${totals.sla}%`} hint={`${totals.onTime} no prazo · ${totals.late} atrasados`} icon={Gavel} tone={totals.sla >= 90 ? 'positive' : 'warning'} />
        <ReportKpi label="Tarefas concluídas" value={totals.tasksDone} icon={CheckCircle2} tone="positive" />
        <ReportKpi label="Horas apontadas" value={formatHours(totals.hours * 60)} icon={Clock} />
        <ReportKpi label="Publicações triadas" value={totals.publications} icon={Inbox} />
      </div>

      <Card>
        <CardHeader className="pb-3"><CardTitle className="font-heading text-sm">Produtividade por advogado</CardTitle></CardHeader>
        <CardContent className="pt-0 overflow-x-auto">
          <Table>
            <TableHeader>
              <TableRow>
                <TableHead>Advogado</TableHead>
                <TableHead className="text-center">Prazos</TableHead>
                <TableHead className="text-center">No prazo</TableHead>
                <TableHead className="text-center">Atrasados / perdidos</TableHead>
                <TableHead className="w-[140px]">SLA</TableHead>
                <TableHead className="text-center">Tarefas concluídas</TableHead>
                <TableHead className="text-right">Horas</TableHead>
                <TableHead className="text-center">Publicações</TableHead>
              </TableRow>
            </TableHeader>
            <TableBody>
              {rows.length === 0 ? (
                <TableRow>
                  <TableCell colSpan={8} className="text-center text-sm text-muted-foreground py-10">
                    Sem atividade no período selecionado.
                  </TableCell>
                </TableRow>
              ) : rows.map(row => (
                <TableRow key={row.key}>
                  <TableCell className="text-sm font-medium max-w-[220px] truncate">{row.name}</TableCell>
                  <TableCell className="text-center text-sm">{row.deadlines}</TableCell>
                  <TableCell className="text-center text-sm text-emerald-700">{row.onTime}</TableCell>
                  <TableCell className="text-center text-sm text-red-600">{row.late}</TableCell>
                  <TableCell>
                    {row.sla === null ? (
                      <span className="text-xs text-muted-foreground">—</span>
                    ) : (
                      <div className="flex items-center gap-2">
                        <Progress value={row.sla} className={cn('h-1.5', row.sla < 70 && '[&>*]:bg-red-500')} />
                        <Badge variant="outline" className={cn('text-[10px] border', row.sla >= 90 ? 'bg-emerald-50 text-emerald-700 border-emerald-200' : row.sla >= 70 ? 'bg-amber-50 text-amber-700 border-amber-200' : 'bg-red-50 text-red-700 border-red-200')}>
                          {row.sla}%
                        </Badge>
                      </div>
                    )}
                  </TableCell>
                  <TableCell className="text-center text-sm">{row.tasksDone}<span className="text-muted-foreground text-xs"> / {row.tasks}</span></TableCell>
                  <TableCell className="text-right text-sm">{formatHours(row.minutes)}</TableCell>
                  <TableCell className="text-center text-sm">{row.publications}</TableCell>
                </TableRow>
              ))}
            </TableBody>
          </Table>
        </CardContent>
      </Card>

      <p className="text-[11px] text-muted-foreground">
        SLA considera prazos cumpridos com registro de conclusão até a data fatal. Publicações são atribuídas pelo
        advogado destinatário informado no DJEN.
      </p>
    </div>
  );
}
