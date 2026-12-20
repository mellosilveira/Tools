import React, { useMemo, useState } from 'react';
import { apiClient } from '@/api/entityClient';
import { useQueryClient } from '@tanstack/react-query';
import { Card, CardContent } from '@/components/ui/card';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { Badge } from '@/components/ui/badge';
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from '@/components/ui/select';
import { Dialog, DialogContent, DialogHeader, DialogTitle } from '@/components/ui/dialog';
import { Download, Pencil, Trash2, CircleCheck, RotateCcw, Search, HandCoins } from 'lucide-react';
import ClientSelect from '@/components/documents/ClientSelect';
import CaseSelect from '@/components/documents/CaseSelect';
import TransactionForm from './TransactionForm';
import PaymentDialog from './PaymentDialog';
import { useAccessControl } from '@/hooks/useAccessControl';
import {
  CATEGORIES, TRANSACTION_TYPES, TRANSACTION_STATUS, PAYMENT_METHODS, effectiveStatus, formatBRL,
  formatFinanceDate, isOpenTransaction, isRevenue, toCSV, downloadCSV,
} from '@/lib/finance';
import { createReimbursement } from '@/lib/financeActions';
import { cn } from '@/lib/utils';
import { toast } from 'sonner';

export default function TransactionTable({ transactions = [] }) {
  const queryClient = useQueryClient();
  const { currentUser } = useAccessControl();
  const [filters, setFilters] = useState({ type: 'all', category: 'all', status: 'all', client: '', case: '', from: '', to: '', search: '' });
  const [editing, setEditing] = useState(null);
  const [paying, setPaying] = useState(null);

  const setFilter = (field, value) => setFilters(prev => ({ ...prev, [field]: value }));

  const filtered = useMemo(() => transactions.filter(transaction => {
    const status = effectiveStatus(transaction);
    if (filters.type !== 'all' && transaction.transaction_type !== filters.type) return false;
    if (filters.category !== 'all' && transaction.category !== filters.category) return false;
    if (filters.status !== 'all' && status !== filters.status) return false;
    if (filters.client && transaction.client_id !== filters.client) return false;
    if (filters.case && transaction.case_id !== filters.case) return false;
    if (filters.from && (transaction.due_date || '') < filters.from) return false;
    if (filters.to && (transaction.due_date || '') > filters.to) return false;
    if (filters.search) {
      const term = filters.search.toLowerCase();
      const haystack = `${transaction.description} ${transaction.client_name || ''} ${transaction.case_title || ''} ${transaction.category || ''}`.toLowerCase();
      if (!haystack.includes(term)) return false;
    }
    return true;
  }), [transactions, filters]);

  const handleDelete = async (transaction) => {
    if (!confirm(`Excluir o lançamento "${transaction.description}"?`)) return;
    try {
      await apiClient.entities.FinancialTransaction.delete(transaction.id);
      queryClient.invalidateQueries({ queryKey: ['financial-transactions'] });
      toast.success('Lançamento excluído');
    } catch {
      toast.error('Sem permissão para excluir este lançamento');
    }
  };

  const handleReimbursement = async (transaction) => {
    try {
      await createReimbursement(transaction, currentUser);
      queryClient.invalidateQueries({ queryKey: ['financial-transactions'] });
      toast.success('Cobrança de reembolso gerada');
    } catch {
      toast.error('Não foi possível gerar o reembolso');
    }
  };

  const handleExport = () => {
    const rows = filtered.map(transaction => [
      formatFinanceDate(transaction.due_date),
      transaction.description,
      TRANSACTION_TYPES[transaction.transaction_type]?.label || transaction.transaction_type,
      transaction.category || '',
      transaction.client_name || '',
      transaction.case_title || '',
      (Number(transaction.amount) || 0).toFixed(2).replace('.', ','),
      TRANSACTION_STATUS[effectiveStatus(transaction)]?.label || '',
      transaction.paid_at ? formatFinanceDate(transaction.paid_at) : '',
      PAYMENT_METHODS[transaction.payment_method] || '',
    ]);
    downloadCSV(
      `lancamentos-financeiros-${new Date().toISOString().slice(0, 10)}.csv`,
      toCSV(rows, ['Vencimento', 'Descrição', 'Tipo', 'Categoria', 'Cliente', 'Processo', 'Valor', 'Status', 'Pago em', 'Forma'])
    );
  };

  return (
    <div className="space-y-3">
      <Card>
        <CardContent className="p-3 space-y-3">
          <div className="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-4 gap-2">
            <div className="relative">
              <Search className="absolute left-3 top-1/2 -translate-y-1/2 h-4 w-4 text-muted-foreground" />
              <Input className="pl-9" placeholder="Buscar descrição, cliente..." value={filters.search} onChange={e => setFilter('search', e.target.value)} />
            </div>
            <Select value={filters.type} onValueChange={v => setFilter('type', v)}>
              <SelectTrigger><SelectValue placeholder="Tipo" /></SelectTrigger>
              <SelectContent>
                <SelectItem value="all">Todos os tipos</SelectItem>
                {Object.entries(TRANSACTION_TYPES).map(([value, meta]) => (
                  <SelectItem key={value} value={value}>{meta.label}</SelectItem>
                ))}
              </SelectContent>
            </Select>
            <Select value={filters.category} onValueChange={v => setFilter('category', v)}>
              <SelectTrigger><SelectValue placeholder="Categoria" /></SelectTrigger>
              <SelectContent>
                <SelectItem value="all">Todas as categorias</SelectItem>
                {CATEGORIES.map(category => (
                  <SelectItem key={category} value={category}>{category}</SelectItem>
                ))}
              </SelectContent>
            </Select>
            <Select value={filters.status} onValueChange={v => setFilter('status', v)}>
              <SelectTrigger><SelectValue placeholder="Status" /></SelectTrigger>
              <SelectContent>
                <SelectItem value="all">Todos os status</SelectItem>
                {Object.entries(TRANSACTION_STATUS).map(([value, meta]) => (
                  <SelectItem key={value} value={value}>{meta.label}</SelectItem>
                ))}
              </SelectContent>
            </Select>
            <div className="flex gap-2">
              <Input type="date" value={filters.from} onChange={e => setFilter('from', e.target.value)} />
              <Input type="date" value={filters.to} onChange={e => setFilter('to', e.target.value)} />
            </div>
            <ClientSelect value={filters.client} onChange={v => setFilter('client', v)} placeholder="Filtrar por cliente" />
            <CaseSelect value={filters.case} clientId={filters.client} onChange={v => setFilter('case', v)} placeholder="Filtrar por processo" />
            <div className="flex items-center gap-2">
              <Button variant="outline" className="w-full" onClick={handleExport}>
                <Download className="h-4 w-4 mr-2" /> Exportar CSV
              </Button>
            </div>
            <p className="text-xs text-muted-foreground self-center">{filtered.length} lançamento{filtered.length !== 1 ? 's' : ''}</p>
          </div>
        </CardContent>
      </Card>

      <Card>
        <CardContent className="p-0 overflow-x-auto">
          {filtered.length === 0 ? (
            <p className="py-14 text-center text-sm text-muted-foreground">Nenhum lançamento encontrado</p>
          ) : (
            <table className="w-full text-sm min-w-[860px]">
              <thead className="bg-muted/40 text-[11px] uppercase tracking-wider text-muted-foreground">
                <tr>
                  <th className="text-left px-4 py-2.5 font-medium">Vencimento</th>
                  <th className="text-left px-4 py-2.5 font-medium">Descrição</th>
                  <th className="text-left px-4 py-2.5 font-medium">Cliente / Caso</th>
                  <th className="text-right px-4 py-2.5 font-medium">Valor</th>
                  <th className="text-left px-4 py-2.5 font-medium">Status</th>
                  <th className="text-right px-4 py-2.5 font-medium">Ações</th>
                </tr>
              </thead>
              <tbody className="divide-y">
                {filtered.map(transaction => {
                  const status = TRANSACTION_STATUS[effectiveStatus(transaction)] || TRANSACTION_STATUS.pendente;
                  const revenue = isRevenue(transaction);
                  return (
                    <tr key={transaction.id} className="hover:bg-muted/20">
                      <td className="px-4 py-2.5 whitespace-nowrap text-muted-foreground">{formatFinanceDate(transaction.due_date)}</td>
                      <td className="px-4 py-2.5">
                        <p className="font-medium truncate max-w-[280px]">{transaction.description}</p>
                        <p className="text-[11px] text-muted-foreground">
                          {TRANSACTION_TYPES[transaction.transaction_type]?.label} · {transaction.category}
                        </p>
                      </td>
                      <td className="px-4 py-2.5">
                        <p className="truncate max-w-[180px]">{transaction.client_name || '—'}</p>
                        <p className="text-[11px] text-muted-foreground truncate max-w-[180px]">{transaction.case_title || '—'}</p>
                      </td>
                      <td className={cn('px-4 py-2.5 text-right font-semibold whitespace-nowrap', revenue ? 'text-emerald-700' : 'text-amber-700')}>
                        {revenue ? '+' : '−'} {formatBRL(transaction.amount)}
                      </td>
                      <td className="px-4 py-2.5">
                        <Badge variant="outline" className={cn('text-[10px] border', status.className)}>{status.label}</Badge>
                      </td>
                      <td className="px-4 py-2.5">
                        <div className="flex items-center justify-end gap-1">
                          {isOpenTransaction(transaction) && (
                            <Button size="sm" variant="ghost" onClick={() => setPaying(transaction)} title="Dar baixa">
                              <CircleCheck className="h-3.5 w-3.5" />
                            </Button>
                          )}
                          {transaction.transaction_type === 'despesa_custa_processual' && transaction.is_reimbursable && (
                            <Button size="sm" variant="ghost" onClick={() => handleReimbursement(transaction)} title="Gerar cobrança de reembolso">
                              <HandCoins className="h-3.5 w-3.5" />
                            </Button>
                          )}
                          <Button size="sm" variant="ghost" onClick={() => setEditing(transaction)} title="Editar">
                            <Pencil className="h-3.5 w-3.5" />
                          </Button>
                          <Button size="sm" variant="ghost" className="text-destructive hover:text-destructive" onClick={() => handleDelete(transaction)} title="Excluir">
                            <Trash2 className="h-3.5 w-3.5" />
                          </Button>
                        </div>
                      </td>
                    </tr>
                  );
                })}
              </tbody>
            </table>
          )}
        </CardContent>
      </Card>

      <Dialog open={!!editing} onOpenChange={(open) => { if (!open) setEditing(null); }}>
        <DialogContent className="max-w-2xl max-h-[90vh] overflow-y-auto">
          <DialogHeader><DialogTitle className="font-heading">Editar lançamento</DialogTitle></DialogHeader>
          {editing && (
            <TransactionForm
              transaction={editing}
              onDone={() => setEditing(null)}
              onCancel={() => setEditing(null)}
            />
          )}
        </DialogContent>
      </Dialog>

      <PaymentDialog transaction={paying} open={!!paying} onClose={() => setPaying(null)} />
    </div>
  );
}
