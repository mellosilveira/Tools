import React, { useState } from 'react';
import { apiClient } from '@/api/entityClient';
import { useQuery, useMutation, useQueryClient } from '@tanstack/react-query';
import { Dialog, DialogContent, DialogDescription, DialogHeader, DialogTitle } from '@/components/ui/dialog';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { Label } from '@/components/ui/label';
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from '@/components/ui/select';
import { Trash2, Plus, Loader2, CalendarDays, Download } from 'lucide-react';
import { useAccessControl } from '@/hooks/useAccessControl';
import { formatDeadlineDate } from '@/lib/deadlineCalculator';
import { toast } from 'sonner';

const SCOPES = {
  nacional: 'Nacional',
  estadual: 'Estadual',
  municipal: 'Municipal',
  tribunal: 'Tribunal',
};

export default function HolidayManager({ open, onOpenChange }) {
  const queryClient = useQueryClient();
  const { currentUser } = useAccessControl();
  const [form, setForm] = useState({ date: '', name: '', scope: 'municipal', court_name: '' });
  const [year, setYear] = useState(String(new Date().getFullYear() + 1));

  const { data: holidays = [], isLoading } = useQuery({
    queryKey: ['court-holidays'],
    queryFn: () => apiClient.entities.CourtHoliday.list('date', 400),
  });

  const invalidate = () => queryClient.invalidateQueries({ queryKey: ['court-holidays'] });

  const createMutation = useMutation({
    mutationFn: (data) => apiClient.entities.CourtHoliday.create(data),
    onSuccess: () => {
      invalidate();
      toast.success('Feriado cadastrado');
      setForm({ date: '', name: '', scope: 'municipal', court_name: '' });
    },
    onError: () => toast.error('Não foi possível cadastrar o feriado'),
  });

  const deleteMutation = useMutation({
    mutationFn: (id) => apiClient.entities.CourtHoliday.delete(id),
    onSuccess: () => { invalidate(); toast.success('Feriado removido'); },
    onError: () => toast.error('Não foi possível remover o feriado'),
  });

  const syncMutation = useMutation({
    mutationFn: async (ano) => {
      const response = await apiClient.functions.invoke('brasilApiLookup', { action: 'feriados', ano });
      const list = response.data?.holidays || [];
      const existingDates = new Set(
        holidays.filter(item => item.scope === 'nacional').map(item => String(item.date).slice(0, 10))
      );
      const toCreate = list
        .filter(item => !existingDates.has(item.date))
        .map(item => ({
          date: item.date,
          name: item.name,
          scope: 'nacional',
          recurring: true,
          company_id: currentUser?.company_id || '',
        }));
      if (toCreate.length) await apiClient.entities.CourtHoliday.bulkCreate(toCreate);
      return toCreate.length;
    },
    onSuccess: (count) => {
      invalidate();
      toast.success(count
        ? `${count} feriado(s) nacional(is) importado(s)`
        : 'Os feriados nacionais deste ano já estavam cadastrados');
    },
    onError: (error) => toast.error(error?.response?.data?.error || 'Não foi possível sincronizar os feriados'),
  });

  const handleSubmit = () => {
    if (!form.date || !form.name.trim()) {
      toast.error('Informe a data e o nome do feriado');
      return;
    }
    createMutation.mutate({
      date: form.date,
      name: form.name.trim(),
      scope: form.scope,
      court_name: form.court_name.trim(),
      recurring: true,
      company_id: currentUser?.company_id || '',
    });
  };

  return (
    <Dialog open={open} onOpenChange={onOpenChange}>
      <DialogContent className="max-w-2xl max-h-[90vh] overflow-y-auto">
        <DialogHeader>
          <DialogTitle className="font-heading flex items-center gap-2">
            <CalendarDays className="h-4 w-4 text-primary/70" /> Feriados e Suspensões
          </DialogTitle>
          <DialogDescription>
            A calculadora de prazos considera estes feriados, os fins de semana e o recesso forense de 20/12 a 20/01 (CPC).
          </DialogDescription>
        </DialogHeader>

        <div className="grid grid-cols-1 sm:grid-cols-2 gap-3 rounded-xl border bg-muted/30 p-3">
          <div className="space-y-1.5">
            <Label>Data</Label>
            <Input type="date" value={form.date} onChange={e => setForm(p => ({ ...p, date: e.target.value }))} />
          </div>
          <div className="space-y-1.5">
            <Label>Nome</Label>
            <Input value={form.name} onChange={e => setForm(p => ({ ...p, name: e.target.value }))} placeholder="Ex: Aniversário da comarca" />
          </div>
          <div className="space-y-1.5">
            <Label>Abrangência</Label>
            <Select value={form.scope} onValueChange={v => setForm(p => ({ ...p, scope: v }))}>
              <SelectTrigger><SelectValue /></SelectTrigger>
              <SelectContent>
                {Object.entries(SCOPES).map(([value, label]) => (
                  <SelectItem key={value} value={value}>{label}</SelectItem>
                ))}
              </SelectContent>
            </Select>
          </div>
          <div className="space-y-1.5">
            <Label>Tribunal / comarca</Label>
            <Input value={form.court_name} onChange={e => setForm(p => ({ ...p, court_name: e.target.value }))} placeholder="Opcional" />
          </div>
          <div className="sm:col-span-2 flex justify-end">
            <Button size="sm" onClick={handleSubmit} disabled={createMutation.isPending}>
              {createMutation.isPending ? <Loader2 className="h-4 w-4 mr-2 animate-spin" /> : <Plus className="h-4 w-4 mr-2" />}
              Cadastrar feriado
            </Button>
          </div>
        </div>

        <div className="flex flex-wrap items-end gap-2 rounded-xl border bg-card p-3">
          <div className="space-y-1.5">
            <Label>Feriados nacionais (BrasilAPI)</Label>
            <Select value={year} onValueChange={setYear}>
              <SelectTrigger className="w-32"><SelectValue /></SelectTrigger>
              <SelectContent>
                {[0, 1, 2, 3].map(offset => {
                  const value = String(new Date().getFullYear() + offset);
                  return <SelectItem key={value} value={value}>{value}</SelectItem>;
                })}
              </SelectContent>
            </Select>
          </div>
          <Button
            size="sm"
            variant="outline"
            onClick={() => syncMutation.mutate(Number(year))}
            disabled={syncMutation.isPending}
          >
            {syncMutation.isPending ? <Loader2 className="h-4 w-4 mr-2 animate-spin" /> : <Download className="h-4 w-4 mr-2" />}
            Sincronizar Feriados Nacionais
          </Button>
        </div>

        <div className="divide-y rounded-xl border">
          {isLoading ? (
            <div className="p-6 flex justify-center"><Loader2 className="h-4 w-4 animate-spin text-muted-foreground" /></div>
          ) : holidays.length === 0 ? (
            <p className="p-6 text-center text-sm text-muted-foreground">Nenhum feriado cadastrado</p>
          ) : holidays.map(holiday => (
            <div key={holiday.id} className="flex items-center gap-3 px-3 py-2.5">
              <div className="flex-1 min-w-0">
                <p className="text-sm font-medium truncate">{holiday.name}</p>
                <p className="text-[11px] text-muted-foreground">
                  {formatDeadlineDate(holiday.date, false)} · {SCOPES[holiday.scope] || holiday.scope}
                  {holiday.court_name ? ` · ${holiday.court_name}` : ''}
                  {holiday.company_id ? '' : ' · global'}
                </p>
              </div>
              <Button
                variant="ghost"
                size="icon"
                className="h-7 w-7 text-muted-foreground hover:text-destructive"
                onClick={() => deleteMutation.mutate(holiday.id)}
              >
                <Trash2 className="h-3.5 w-3.5" />
              </Button>
            </div>
          ))}
        </div>
      </DialogContent>
    </Dialog>
  );
}
