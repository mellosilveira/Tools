import React, { useMemo } from 'react';
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card';
import { BarChart, Bar, XAxis, YAxis, Tooltip, ResponsiveContainer, CartesianGrid, Legend } from 'recharts';
import { monthBuckets, isWithinRange, isRevenue, formatBRL } from '@/lib/finance';
import { TrendingUp } from 'lucide-react';

export default function CashFlowChart({ transactions = [] }) {
  const data = useMemo(() => {
    const buckets = monthBuckets(6);
    return buckets.map(bucket => {
      const inMonth = transactions.filter(t => {
        const reference = t.status === 'pago' ? t.paid_at : t.due_date;
        return isWithinRange(reference, bucket) && t.status !== 'cancelado';
      });
      const receitas = inMonth.filter(isRevenue).reduce((sum, t) => sum + (Number(t.amount) || 0), 0);
      const despesas = inMonth.filter(t => !isRevenue(t)).reduce((sum, t) => sum + (Number(t.amount) || 0), 0);
      return { month: bucket.label, Receitas: Math.round(receitas), Despesas: Math.round(despesas) };
    });
  }, [transactions]);

  return (
    <Card>
      <CardHeader className="pb-2">
        <CardTitle className="font-heading text-base flex items-center gap-2">
          <TrendingUp className="h-4 w-4 text-primary/70" /> Receitas vs. Despesas
        </CardTitle>
        <p className="text-[11px] text-muted-foreground">Últimos 6 meses · pagos pela data de baixa, previstos pelo vencimento</p>
      </CardHeader>
      <CardContent className="pt-2">
        <div className="h-64 w-full">
          <ResponsiveContainer width="100%" height="100%">
            <BarChart data={data} margin={{ top: 4, right: 4, left: -18, bottom: 0 }}>
              <CartesianGrid strokeDasharray="3 3" stroke="hsl(var(--border))" vertical={false} />
              <XAxis dataKey="month" tick={{ fontSize: 11 }} stroke="hsl(var(--muted-foreground))" />
              <YAxis tick={{ fontSize: 11 }} stroke="hsl(var(--muted-foreground))" tickFormatter={(v) => `${v / 1000}k`} />
              <Tooltip formatter={(value) => formatBRL(value)} contentStyle={{ fontSize: 12, borderRadius: 8 }} />
              <Legend wrapperStyle={{ fontSize: 12 }} />
              <Bar dataKey="Receitas" fill="hsl(var(--primary))" radius={[4, 4, 0, 0]} />
              <Bar dataKey="Despesas" fill="#f59e0b" radius={[4, 4, 0, 0]} />
            </BarChart>
          </ResponsiveContainer>
        </div>
      </CardContent>
    </Card>
  );
}
