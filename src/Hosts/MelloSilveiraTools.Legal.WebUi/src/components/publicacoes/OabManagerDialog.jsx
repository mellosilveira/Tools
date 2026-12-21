import React, { useState } from 'react';
import { apiClient } from '@/api/entityClient';
import { useQuery, useMutation, useQueryClient } from '@tanstack/react-query';
import { Dialog, DialogContent, DialogDescription, DialogHeader, DialogTitle } from '@/components/ui/dialog';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { Label } from '@/components/ui/label';
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from '@/components/ui/select';
import { Loader2, Plus, Trash2, UserCheck } from 'lucide-react';
import { toast } from 'sonner';
import { useAccessControl } from '@/hooks/useAccessControl';
import { OAB_UFS, onlyDigits } from '@/lib/publicacoes';

export default function OabManagerDialog({ open, onOpenChange }) {
  const queryClient = useQueryClient();
  const { currentUser } = useAccessControl();
  const [form, setForm] = useState({ lawyer_name: '', oab_number: '', oab_uf: '' });

  const { data: oabs = [], isLoading } = useQuery({
    queryKey: ['monitored-oabs'],
    queryFn: () => apiClient.entities.MonitoredOab.list('oab_number', 100),
  });

  const invalidate = () => queryClient.invalidateQueries({ queryKey: ['monitored-oabs'] });

  const createMutation = useMutation({
    mutationFn: (data) => apiClient.entities.MonitoredOab.create(data),
    onSuccess: () => {
      invalidate();
      toast.success('OAB monitorada cadastrada');
      setForm({ lawyer_name: '', oab_number: '', oab_uf: '' });
    },
    onError: () => toast.error('Não foi possível cadastrar a OAB'),
  });

  const deleteMutation = useMutation({
    mutationFn: (id) => apiClient.entities.MonitoredOab.delete(id),
    onSuccess: () => { invalidate(); toast.success('Monitoramento removido'); },
    onError: () => toast.error('Sem permissão para remover este monitoramento'),
  });

  const handleSubmit = () => {
    const oabNumber = onlyDigits(form.oab_number);
    if (!oabNumber || !form.oab_uf) {
      toast.error('Informe o número da OAB e a UF');
      return;
    }
    createMutation.mutate({
      company_id: currentUser?.company_id || '',
      lawyer_name: form.lawyer_name.trim(),
      oab_number: oabNumber,
      oab_uf: form.oab_uf,
      active: true,
    });
  };

  return (
    <Dialog open={open} onOpenChange={onOpenChange}>
      <DialogContent className="max-w-xl max-h-[90vh] overflow-y-auto">
        <DialogHeader>
          <DialogTitle className="font-heading flex items-center gap-2">
            <UserCheck className="h-4 w-4 text-primary/70" /> OABs monitoradas
          </DialogTitle>
          <DialogDescription>
            Cadastre as inscrições da equipe para consultar o DJEN com um clique.
          </DialogDescription>
        </DialogHeader>

        <div className="grid grid-cols-1 sm:grid-cols-4 gap-3 rounded-xl border bg-muted/30 p-3">
          <div className="space-y-1.5 sm:col-span-2">
            <Label>Advogado</Label>
            <Input value={form.lawyer_name} onChange={e => setForm(p => ({ ...p, lawyer_name: e.target.value }))} placeholder="Nome do advogado" />
          </div>
          <div className="space-y-1.5">
            <Label>OAB</Label>
            <Input value={form.oab_number} onChange={e => setForm(p => ({ ...p, oab_number: e.target.value }))} placeholder="123456" />
          </div>
          <div className="space-y-1.5">
            <Label>UF</Label>
            <Select value={form.oab_uf} onValueChange={v => setForm(p => ({ ...p, oab_uf: v }))}>
              <SelectTrigger><SelectValue placeholder="UF" /></SelectTrigger>
              <SelectContent>
                {OAB_UFS.map(uf => <SelectItem key={uf} value={uf}>{uf}</SelectItem>)}
              </SelectContent>
            </Select>
          </div>
          <div className="sm:col-span-4 flex justify-end">
            <Button size="sm" onClick={handleSubmit} disabled={createMutation.isPending}>
              {createMutation.isPending ? <Loader2 className="h-4 w-4 mr-2 animate-spin" /> : <Plus className="h-4 w-4 mr-2" />}
              Adicionar OAB
            </Button>
          </div>
        </div>

        <div className="divide-y rounded-xl border">
          {isLoading ? (
            <div className="p-6 flex justify-center"><Loader2 className="h-4 w-4 animate-spin text-muted-foreground" /></div>
          ) : oabs.length === 0 ? (
            <p className="p-6 text-center text-sm text-muted-foreground">Nenhuma OAB monitorada ainda</p>
          ) : oabs.map(oab => (
            <div key={oab.id} className="flex items-center gap-3 px-3 py-2.5">
              <div className="flex-1 min-w-0">
                <p className="text-sm font-medium truncate">
                  {oab.lawyer_name || 'Advogado'} · OAB {oab.oab_number}/{oab.oab_uf}
                </p>
                <p className="text-[11px] text-muted-foreground">
                  {oab.last_synced_at ? `Última sincronização em ${new Date(oab.last_synced_at).toLocaleString('pt-BR')}` : 'Ainda não sincronizada'}
                </p>
              </div>
              <Button
                variant="ghost"
                size="icon"
                className="h-7 w-7 text-muted-foreground hover:text-destructive"
                onClick={() => deleteMutation.mutate(oab.id)}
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
