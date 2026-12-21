import React from 'react';
import { formatPercent } from '@/lib/monetary';

export default function IndicesTable({ rows = [], indexLabel }) {
  if (!rows.length) return null;

  return (
    <div className="rounded-lg border overflow-hidden">
      <div className="px-3 py-2 bg-muted/40 flex items-center justify-between">
        <p className="text-[11px] font-medium">Índices do período · {indexLabel}</p>
        <p className="text-[10px] text-muted-foreground">{rows.length} mês(es)</p>
      </div>
      <div className="max-h-64 overflow-y-auto">
        <table className="w-full text-sm">
          <thead className="sticky top-0 bg-card">
            <tr className="text-left text-[10px] uppercase tracking-wider text-muted-foreground">
              <th className="px-3 py-1.5 font-medium">Mês</th>
              <th className="px-3 py-1.5 font-medium text-right">Variação</th>
            </tr>
          </thead>
          <tbody>
            {rows.map((row) => (
              <tr key={row.period} className="border-t">
                <td className="px-3 py-1.5 font-mono text-[12px]">{row.period}</td>
                <td className="px-3 py-1.5 text-right tabular-nums text-[12px]">{formatPercent(row.pct)}</td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
    </div>
  );
}
