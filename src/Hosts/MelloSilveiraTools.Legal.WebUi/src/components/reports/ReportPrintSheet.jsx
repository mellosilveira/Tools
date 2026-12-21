import React from 'react';
import { format } from 'date-fns';
import { RISK_LEVELS } from '@/lib/reports';
import { formatCurrency } from '@/lib/legalLabels';

export default function ReportPrintSheet({ cases, summary, filtersLabel }) {
  return (
    <div className="report-print-sheet hidden print:block text-[11px] text-black">
      <div className="border-b pb-3 mb-4">
        <h1 className="text-lg font-bold">Relatório Executivo de Provisionamento</h1>
        <p className="text-[10px]">
          Emitido em {format(new Date(), 'dd/MM/yyyy HH:mm')} · {filtersLabel}
        </p>
      </div>

      <div className="grid grid-cols-4 gap-3 mb-4">
        <div><p className="text-[9px] uppercase">Processos ativos</p><p className="font-bold text-sm">{summary.activeCount}</p></div>
        <div><p className="text-[9px] uppercase">Valor das causas</p><p className="font-bold text-sm">{formatCurrency(summary.totalValue)}</p></div>
        <div><p className="text-[9px] uppercase">Total provisionado</p><p className="font-bold text-sm">{formatCurrency(summary.totalProvisioned)}</p></div>
        <div><p className="text-[9px] uppercase">Êxito / acordos</p><p className="font-bold text-sm">{summary.successRate}%</p></div>
      </div>

      <p className="mb-2">
        Provisão por risco: Provável {formatCurrency(summary.provisioned.provavel)} ·
        Possível {formatCurrency(summary.provisioned.possivel)} ·
        Remoto {formatCurrency(summary.provisioned.remoto)}
      </p>

      <table className="w-full border-collapse">
        <thead>
          <tr className="border-b">
            <th className="text-left py-1">Cliente</th>
            <th className="text-left py-1">CNJ</th>
            <th className="text-left py-1">Área</th>
            <th className="text-right py-1">Valor da causa</th>
            <th className="text-left py-1">Risco</th>
            <th className="text-right py-1">Provisionado</th>
          </tr>
        </thead>
        <tbody>
          {cases.map(item => (
            <tr key={item.id} className="border-b border-gray-200">
              <td className="py-1 pr-2">{item.client_name || '—'}</td>
              <td className="py-1 pr-2">{item.cnj_number || '—'}</td>
              <td className="py-1 pr-2">{item.practice_area || '—'}</td>
              <td className="py-1 text-right">{formatCurrency(Number(item.case_value) || 0)}</td>
              <td className="py-1 pr-2">{RISK_LEVELS[item.risk_level || 'nao_avaliado']?.label}</td>
              <td className="py-1 text-right">{formatCurrency(Number(item.provisioned_value) || 0)}</td>
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  );
}
