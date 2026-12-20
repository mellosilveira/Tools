import React, { useEffect, useMemo, useState } from 'react';
import { useQueryClient } from '@tanstack/react-query';
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { Badge } from '@/components/ui/badge';
import { Checkbox } from '@/components/ui/checkbox';
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from '@/components/ui/select';
import { Dialog, DialogContent, DialogHeader, DialogTitle } from '@/components/ui/dialog';
import { Timer, Play, Pause, Save, Plus, Receipt, Loader2, Pencil } from 'lucide-react';
import TimeEntryForm from './TimeEntryForm';
import CaseSelect from '@/components/documents/CaseSelect';
import { useAccessControl } from '@/hooks/useAccessControl';
import { BILLING_STATUS, entryAmount, formatBRL, formatFinanceDate, formatHours } from '@/lib/finance';
import { billTimeEntries, logFinancialAction } from '@/lib/financeActions';
import { cn } from '@/lib/utils';
import { toast } from 'sonner';

export default function TimesheetPanel({ entries = [], canManage = false }) {
  const queryClient = useQueryClient();
  const { currentUser } = useAccessControl();
  const [seconds, setSeconds] = useState(0);
  const [running, setRunning] = useState(false);
  const [formOpen, setFormOpen] = useState(false);
  const [formDefaults, setFormDefaults] = useState({});
  const [editing, setEditing] = useState(null);
  const [selected, setSelected] = useState([]);
  const [billing, setBilling] = useState(false);
  const [filters, setFilters] = useState({ user: 'all', case: '', status: 'all' });

  useEffect(() => {
    if (!running) return undefined;
    const interval = setInterval(() => setSeconds(value => value + 1), 1000);
    return () => clearInterval(interval);
  }, [running]);

  const lawyers = useMemo(
    () => Array.from(new Set(entries.map(entry => entry.user_name).filter(Boolean))),
    [entries]
  );

  const filtered = useMemo(() => entries.filter(entry => {
    if (filters.user !== 'all' && entry.user_name !== filters.user) return false;
    if (filters.case && entry.case_id !== filters.case) return false;
    if (filters.status !== 'all' && entry.billing_status !== filters.status) return false;
    return true;
  }), [entries, filters]);

  const billable = filtered.filter(entry => entry.billing_status === 'nao_faturado' && entry.is_billable !== false);
  const selectedEntries = billable.filter(entry => selected.includes(entry.id));
  const selectedTotal = selectedEntries.reduce((sum, entry) => sum + entryAmount(entry), 0);
  const openTotal = billable.reduce((sum, entry) => sum + entryAmount(entry), 0);
  const openMinutes = billable.reduce((sum, entry) => sum + (Number(entry.duration_minutes) || 0), 0);

  const toggleSelected = (id) => setSelected(prev => (prev.includes(id) ? prev.filter(item => item !== id) : [...prev, id]));

  const openTimerForm = () => {
    if (seconds < 30) {
      toast.error('Registre pelo menos 30 segundos no cronômetro');
      return;
    }
    setFormDefaults({ duration_minutes: Math.max(1, Math.round(seconds / 60)), description: 'Tempo cronometrado' });
    setEditing(null);
    setFormOpen(true);
  };

  const handleBill = async () => {
    if (selectedEntries.length === 0) return;
    setBilling(true);
    try {
      const { total } = await billTimeEntries(selectedEntries, currentUser);
      await logFinancialAction(
        'faturamento_horas',
        `Faturamento de horas: ${selectedEntries.length} apontamento(s) · ${formatBRL(total)}`,
        currentUser
      );
      queryClient.invalidateQueries({ queryKey: ['time-entries'] });
      queryClient.invalidateQueries({ queryKey: ['financial-transactions'] });
      queryClient.invalidateQueries({ queryKey: ['audit-logs'] });
      setSelected([]);
      toast.success('Horas faturadas e lançamento criado');
    } catch {
      toast.error('Não foi possível faturar as horas selecionadas');
    } finally {
      setBilling(false);
    }
  };

  return (
    <div className="space-y-4">
      <div className="grid grid-cols-1 lg:grid-cols-3 gap-3">
        <Card className="lg:col-span-1">
          <CardHeader className="pb-2">
            <CardTitle className="font-heading text-base flex items-center gap-2">
              <Timer className="h-4 w-4 text-primary/70" /> Cronômetro
            </CardTitle>
          </CardHeader>
          <CardContent className="space-y-3">
            <p className="font-heading text-3xl font-bold tabular-nums text-center">
              {String(Math.floor(seconds / 3600)).padStart(2, '0')}:{String(Math.floor((seconds % 3600) / 60)).padStart(2, '0')}:{String(seconds % 60).padStart(2, '0')}
            </p>
            <div className="flex gap-2">
              <Button className="flex-1" variant={running ? 'outline' : 'default'} onClick={() => setRunning(prev => !prev)}>
                {running ? <><Pause className="h-4 w-4 mr-2" /> Pausar</> : <><Play className="h-4 w-4 mr-2" /> Iniciar</>}
              </Button>
              <Button className="flex-1" variant="secondary" onClick={openTimerForm}>
                <Save className="h-4 w-4 mr-2" /> Salvar no caso
              </Button>
            </div>
            <Button variant="ghost" size="sm" className="w-full" onClick={() => { setSeconds(0); setRunning(false); }}>
              Zerar cronômetro
            </Button>
          </CardContent>
        </Card>

        <Card className="lg:col-span-2">
          <CardContent className="p-4 grid grid-cols-1 sm:grid-cols-3 gap-3 items-center h-full">
            <div>
              <p className="text-[10px] uppercase tracking-wider text-muted-foreground">Horas não faturadas</p>
              <p className="font-heading text-xl font-bold">{formatHours(openMinutes)}</p>
            </div>
            <div>
              <p className="text-[10px] uppercase tracking-wider text-muted-foreground">Valor a faturar</p>
              <p className="font-heading text-xl font-bold">{formatBRL(openTotal)}</p>
            </div>
            <div className="flex sm:justify-end">
              <Button size="sm" onClick={() => { setFormDefaults({}); setEditing(null); setFormOpen(true); }}>
                <Plus className="h-4 w-4 mr-2" /> Lançamento manual
              </Button>
            </div>
          </CardContent>
        </Card>
      </div>

      <Card>
        <CardContent className="p-3 space-y-3">
          <div className="grid grid-cols-1 sm:grid-cols-3 gap-2">
            <Select value={filters.user} onValueChange={v => setFilters(prev => ({ ...prev, user: v }))}>
              <SelectTrigger><SelectValue placeholder="Advogado" /></SelectTrigger>
              <SelectContent>
                <SelectItem value="all">Todos os advogados</SelectItem>
                {lawyers.map(name => <SelectItem key={name} value={name}>{name}</SelectItem>)}
              </SelectContent>
            </Select>
            <CaseSelect value={filters.case} onChange={v => setFilters(prev => ({ ...prev, case: v }))} placeholder="Filtrar por processo" />
            <Select value={filters.status} onValueChange={v => setFilters(prev => ({ ...prev, status: v }))}>
              <SelectTrigger><SelectValue placeholder="Faturamento" /></SelectTrigger>
              <SelectContent>
                <SelectItem value="all">Todos os status</SelectItem>
                {Object.entries(BILLING_STATUS).map(([value, meta]) => (
                  <SelectItem key={value} value={value}>{meta.label}</SelectItem>
                ))}
              </SelectContent>
            </Select>
          </div>

          {canManage && (
            <div className="flex flex-wrap items-center justify-between gap-2 rounded-lg border bg-muted/30 px-3 py-2">
              <p className="text-xs text-muted-foreground">
                {selectedEntries.length} selecionado{selectedEntries.length !== 1 ? 's' : ''} · {formatBRL(selectedTotal)}
              </p>
              <Button size="sm" onClick={handleBill} disabled={selectedEntries.length === 0 || billing}>
                {billing ? <Loader2 className="h-4 w-4 mr-2 animate-spin" /> : <Receipt className="h-4 w-4 mr-2" />}
                Faturar Horas Selecionadas
              </Button>
            </div>
          )}
        </CardContent>
      </Card>

      <Card>
        <CardContent className="p-0 overflow-x-auto">
          {filtered.length === 0 ? (
            <p className="py-14 text-center text-sm text-muted-foreground">Nenhum apontamento encontrado</p>
          ) : (
            <table className="w-full text-sm min-w-[760px]">
              <thead className="bg-muted/40 text-[11px] uppercase tracking-wider text-muted-foreground">
                <tr>
                  {canManage && <th className="w-8 px-3 py-2.5" />}
                  <th className="text-left px-4 py-2.5 font-medium">Data</th>
                  <th className="text-left px-4 py-2.5 font-medium">Advogado</th>
                  <th className="text-left px-4 py-2.5 font-medium">Processo</th>
                  <th className="text-left px-4 py-2.5 font-medium">Descrição</th>
                  <th className="text-right px-4 py-2.5 font-medium">Duração</th>
                  <th className="text-right px-4 py-2.5 font-medium">Valor</th>
                  <th className="text-left px-4 py-2.5 font-medium">Status</th>
                  <th className="text-right px-4 py-2.5 font-medium" />
                </tr>
              </thead>
              <tbody className="divide-y">
                {filtered.map(entry => {
                  const status = BILLING_STATUS[entry.billing_status] || BILLING_STATUS.nao_faturado;
                  const selectable = canManage && entry.billing_status === 'nao_faturado' && entry.is_billable !== false;
                  return (
                    <tr key={entry.id} className="hover:bg-muted/20">
                      {canManage && (
                        <td className="px-3 py-2.5">
                          {selectable && (
                            <Checkbox
                              checked={selected.includes(entry.id)}
                              onCheckedChange={() => toggleSelected(entry.id)}
                            />
                          )}
                        </td>
                      )}
                      <td className="px-4 py-2.5 whitespace-nowrap text-muted-foreground">{formatFinanceDate(entry.entry_date)}</td>
                      <td className="px-4 py-2.5 truncate max-w-[140px]">{entry.user_name || '—'}</td>
                      <td className="px-4 py-2.5 truncate max-w-[180px]">{entry.case_title || '—'}</td>
                      <td className="px-4 py-2.5">
                        <p className="truncate max-w-[240px]">{entry.description || '—'}</p>
                        <p className="text-[11px] text-muted-foreground truncate max-w-[240px]">{entry.client_name || ''}</p>
                      </td>
                      <td className="px-4 py-2.5 text-right whitespace-nowrap">{formatHours(entry.duration_minutes)}</td>
                      <td className="px-4 py-2.5 text-right font-medium whitespace-nowrap">{formatBRL(entryAmount(entry))}</td>
                      <td className="px-4 py-2.5">
                        <Badge variant="outline" className={cn('text-[10px] border', status.className)}>{status.label}</Badge>
                      </td>
                      <td className="px-4 py-2.5 text-right">
                        <Button size="sm" variant="ghost" onClick={() => { setEditing(entry); setFormDefaults({}); setFormOpen(true); }}>
                          <Pencil className="h-3.5 w-3.5" />
                        </Button>
                      </td>
                    </tr>
                  );
                })}
              </tbody>
            </table>
          )}
        </CardContent>
      </Card>

      <Dialog
        open={formOpen}
        onOpenChange={(open) => {
          if (!open) { setFormOpen(false); setEditing(null); setFormDefaults({}); }
        }}
      >
        <DialogContent className="max-w-2xl max-h-[90vh] overflow-y-auto">
          <DialogHeader>
            <DialogTitle className="font-heading">{editing ? 'Editar apontamento' : 'Apontar horas'}</DialogTitle>
          </DialogHeader>
          <TimeEntryForm
            entry={editing}
            defaults={formDefaults}
            onDone={() => {
              setFormOpen(false);
              setEditing(null);
              setFormDefaults({});
              if (seconds > 0) { setSeconds(0); setRunning(false); }
            }}
            onCancel={() => { setFormOpen(false); setEditing(null); setFormDefaults({}); }}
          />
        </DialogContent>
      </Dialog>
    </div>
  );
}
