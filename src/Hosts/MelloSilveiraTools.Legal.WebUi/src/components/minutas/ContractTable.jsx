import React from 'react';
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table';
import ContractStatusBadge from './ContractStatusBadge';
import { DOC_TYPES, SIGNATURE_METHODS, contractDaysToExpire } from '@/lib/minutas';
import { cn } from '@/lib/utils';

const docTypeLabel = (value) => DOC_TYPES.find((item) => item.value === value)?.label || 'Minuta';
const signatureLabel = (value) => SIGNATURE_METHODS.find((item) => item.value === value)?.label || '—';

const formatDate = (value) => {
  if (!value) return '—';
  const raw = String(value).slice(0, 10).split('-');
  return raw.length === 3 ? `${raw[2]}/${raw[1]}/${raw[0]}` : String(value);
};

export default function ContractTable({ contracts, onSelect }) {
  return (
    <div className="rounded-xl border bg-card overflow-x-auto">
      <Table>
        <TableHeader>
          <TableRow>
            <TableHead>Minuta / Contrato</TableHead>
            <TableHead>Cliente</TableHead>
            <TableHead>Tipo</TableHead>
            <TableHead>Status</TableHead>
            <TableHead>Assinatura</TableHead>
            <TableHead>Vigência</TableHead>
            <TableHead>Versão</TableHead>
          </TableRow>
        </TableHeader>
        <TableBody>
          {contracts.length === 0 ? (
            <TableRow>
              <TableCell colSpan={7} className="text-center py-12 text-sm text-muted-foreground">
                Nenhuma minuta encontrada com os filtros atuais
              </TableCell>
            </TableRow>
          ) : contracts.map((contract) => {
            const days = contractDaysToExpire(contract);
            const expiring = days !== null && days >= 0 && days <= 30;
            return (
              <TableRow key={contract.id} className="cursor-pointer" onClick={() => onSelect?.(contract)}>
                <TableCell className="font-medium max-w-[280px]">
                  <p className="truncate">{contract.title}</p>
                  {contract.case_title && <p className="text-[11px] text-muted-foreground truncate">{contract.case_title}</p>}
                </TableCell>
                <TableCell className="text-sm text-muted-foreground max-w-[180px] truncate">{contract.client_name || '—'}</TableCell>
                <TableCell className="text-xs text-muted-foreground">{docTypeLabel(contract.doc_type)}</TableCell>
                <TableCell><ContractStatusBadge status={contract.lifecycle_status} /></TableCell>
                <TableCell className="text-xs text-muted-foreground">{signatureLabel(contract.signature_method)}</TableCell>
                <TableCell className={cn('text-xs', expiring ? 'text-amber-600 font-medium' : 'text-muted-foreground')}>
                  {formatDate(contract.expiration_date)}
                  {expiring && <span className="block text-[10px]">vence em {days}d</span>}
                </TableCell>
                <TableCell className="text-xs text-muted-foreground">v{contract.version_number || 1}</TableCell>
              </TableRow>
            );
          })}
        </TableBody>
      </Table>
    </div>
  );
}
