import React, { useState } from 'react';
import { apiClient } from '@/api/entityClient';
import { useQuery, useQueryClient } from '@tanstack/react-query';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { Label } from '@/components/ui/label';
import { Textarea } from '@/components/ui/textarea';
import { Badge } from '@/components/ui/badge';
import { Dialog, DialogContent, DialogHeader, DialogTitle } from '@/components/ui/dialog';
import { Loader2, RefreshCw, Plus, History, Info, Sparkles, MessageCircle } from 'lucide-react';
import { toast } from 'sonner';
import { useAccessControl } from '@/hooks/useAccessControl';
import AiActionDialog from '@/components/ai/AiActionDialog';
import MovementPortalToggle from '@/components/cases/MovementPortalToggle';
import WhatsAppDialog from '@/components/whatsapp/WhatsAppDialog';

const formatMovementDate = (value) => {
  if (!value) return '—';
  const date = new Date(value);
  if (Number.isNaN(date.getTime())) return '—';
  return date.toLocaleString('pt-BR', { dateStyle: 'short', timeStyle: 'short' });
};

export default function CaseMovementsTab({ legalCase }) {
  const queryClient = useQueryClient();
  const { currentUser, canCreateDocument } = useAccessControl();
  const [syncing, setSyncing] = useState(false);
  const [manualOpen, setManualOpen] = useState(false);
  const [saving, setSaving] = useState(false);
  const [form, setForm] = useState({ movement_name: '', movement_date: '', complements_text: '' });
  const [aiOpen, setAiOpen] = useState(false);
  const [waOpen, setWaOpen] = useState(false);

  const { data: client } = useQuery({
    queryKey: ['client', legalCase.client_id],
    queryFn: async () => {
      const found = await apiClient.entities.Client.filter({ id: legalCase.client_id });
      return found[0] || null;
    },
    enabled: !!legalCase.client_id,
  });

  const { data: movements = [], isLoading } = useQuery({
    queryKey: ['case-movements', legalCase.id],
    queryFn: async () => {
      const page = await apiClient.entities.CaseMovement.filter(
        { case_id: legalCase.id },
        { sort: '-movement_date', limit: 200 }
      );
      return page.items;
    },
  });

  const invalidate = () => queryClient.invalidateQueries({ queryKey: ['case-movements', legalCase.id] });

  const handleSync = async () => {
    if (!legalCase.cnj_number) {
      toast.error('Cadastre o número CNJ do processo para sincronizar os andamentos');
      return;
    }
    setSyncing(true);
    try {
      const response = await apiClient.functions.invoke('datajudQuery', { cnjNumber: legalCase.cnj_number });
      const data = response.data || {};
      if (!data.found) {
        toast.error(data.error || 'Processo não localizado no DataJud');
        return;
      }
      const incoming = data.movements || [];
      if (!incoming.length) {
        toast.info('O tribunal ainda não enviou andamentos deste processo ao CNJ.');
        return;
      }

      const existing = await apiClient.entities.CaseMovement.filter({
        case_id: legalCase.id,
        external_hash: { $in: incoming.map(item => item.hash) },
      });
      const existingHashes = new Set(existing.map(item => item.external_hash));

      const toCreate = incoming
        .filter(item => !existingHashes.has(item.hash))
        .map(item => ({
          company_id: currentUser?.company_id || '',
          case_id: legalCase.id,
          case_title: legalCase.title || '',
          client_id: legalCase.client_id || '',
          movement_code: item.code || '',
          movement_name: item.name || 'Movimento',
          movement_date: item.date,
          complements_text: item.complements || '',
          source: 'datajud',
          external_hash: item.hash,
        }));

      if (toCreate.length) await apiClient.entities.CaseMovement.bulkCreate(toCreate);
      invalidate();
      toast.success(toCreate.length
        ? `${toCreate.length} andamento(s) sincronizado(s) do DataJud`
        : 'Todos os andamentos do tribunal já estavam sincronizados');
    } catch (error) {
      toast.error(error?.response?.data?.error || 'Não foi possível consultar o DataJud agora.');
    } finally {
      setSyncing(false);
    }
  };

  const handleManualSave = async () => {
    if (!form.movement_name.trim() || !form.movement_date) {
      toast.error('Informe a descrição e a data do andamento');
      return;
    }
    setSaving(true);
    try {
      await apiClient.entities.CaseMovement.create({
        company_id: currentUser?.company_id || '',
        case_id: legalCase.id,
        case_title: legalCase.title || '',
        client_id: legalCase.client_id || '',
        movement_name: form.movement_name.trim(),
        movement_date: new Date(form.movement_date).toISOString(),
        complements_text: form.complements_text.trim(),
        source: 'manual',
        external_hash: `manual-${Date.now()}`,
      });
      invalidate();
      toast.success('Andamento registrado');
      setForm({ movement_name: '', movement_date: '', complements_text: '' });
      setManualOpen(false);
    } catch {
      toast.error('Não foi possível registrar o andamento');
    } finally {
      setSaving(false);
    }
  };

  return (
    <div className="space-y-4">
      <div className="flex flex-wrap items-center justify-between gap-2">
        <p className="text-xs text-muted-foreground flex items-center gap-1.5">
          <Info className="h-3.5 w-3.5 text-primary/60" />
          O DataJud reflete a última sincronização enviada pelo tribunal ao CNJ.
        </p>
        <div className="flex gap-2">
          <Button size="sm" variant="outline" onClick={() => setWaOpen(true)}>
            <MessageCircle className="h-3.5 w-3.5 mr-1.5" /> Enviar pelo WhatsApp
          </Button>
          <Button size="sm" variant="outline" onClick={() => setAiOpen(true)} disabled={!movements.length}>
            <Sparkles className="h-3.5 w-3.5 mr-1.5" /> Explicar para o cliente
          </Button>
          {canCreateDocument && (
            <Button size="sm" variant="outline" onClick={() => setManualOpen(true)}>
              <Plus className="h-3.5 w-3.5 mr-1.5" /> Andamento manual
            </Button>
          )}
          <Button size="sm" onClick={handleSync} disabled={syncing}>
            {syncing ? <Loader2 className="h-3.5 w-3.5 mr-1.5 animate-spin" /> : <RefreshCw className="h-3.5 w-3.5 mr-1.5" />}
            Sincronizar Andamentos (DataJud)
          </Button>
        </div>
      </div>

      {isLoading ? (
        <div className="py-10 flex justify-center"><Loader2 className="h-4 w-4 animate-spin text-muted-foreground" /></div>
      ) : movements.length === 0 ? (
        <div className="py-14 text-center rounded-xl border bg-muted/20">
          <History className="h-9 w-9 text-muted-foreground/25 mx-auto mb-2" />
          <p className="text-sm text-muted-foreground">Nenhum andamento registrado</p>
          <p className="text-xs text-muted-foreground/70 mt-1">Sincronize com o DataJud ou registre um andamento manual.</p>
        </div>
      ) : (
        <ol className="relative border-l border-border ml-2 space-y-4">
          {movements.map(movement => (
            <li key={movement.id} className="ml-4">
              <span className="absolute -left-[5px] mt-1.5 h-2.5 w-2.5 rounded-full bg-primary/40 border border-background" />
              <div className="flex flex-wrap items-center gap-2">
                <p className="text-[11px] text-muted-foreground font-medium">{formatMovementDate(movement.movement_date)}</p>
                <Badge variant="outline" className="text-[10px]">
                  {movement.source === 'manual' ? 'Manual' : 'DataJud'}
                </Badge>
                {movement.visible_to_client && (
                  <Badge variant="outline" className="text-[10px] border-primary/30 bg-primary/5 text-primary">
                    Portal
                  </Badge>
                )}
                {canCreateDocument && <MovementPortalToggle movement={movement} legalCase={legalCase} />}
              </div>
              <p className="text-sm font-medium text-foreground/90">{movement.movement_name}</p>
              {movement.complements_text && (
                <p className="text-xs text-muted-foreground mt-0.5">{movement.complements_text}</p>
              )}
            </li>
          ))}
        </ol>
      )}

      <Dialog open={manualOpen} onOpenChange={setManualOpen}>
        <DialogContent className="max-w-lg">
          <DialogHeader><DialogTitle className="font-heading">Registrar andamento manual</DialogTitle></DialogHeader>
          <div className="space-y-3">
            <div className="space-y-1.5">
              <Label>Descrição *</Label>
              <Input
                value={form.movement_name}
                onChange={e => setForm(prev => ({ ...prev, movement_name: e.target.value }))}
                placeholder="Ex: Juntada de petição"
              />
            </div>
            <div className="space-y-1.5">
              <Label>Data e hora *</Label>
              <Input
                type="datetime-local"
                value={form.movement_date}
                onChange={e => setForm(prev => ({ ...prev, movement_date: e.target.value }))}
              />
            </div>
            <div className="space-y-1.5">
              <Label>Complemento</Label>
              <Textarea
                rows={2}
                value={form.complements_text}
                onChange={e => setForm(prev => ({ ...prev, complements_text: e.target.value }))}
                placeholder="Detalhes do andamento"
              />
            </div>
            <div className="flex justify-end gap-2 pt-1">
              <Button variant="outline" onClick={() => setManualOpen(false)}>Cancelar</Button>
              <Button onClick={handleManualSave} disabled={saving}>
                {saving && <Loader2 className="h-4 w-4 mr-2 animate-spin" />}
                Registrar
              </Button>
            </div>
          </div>
        </DialogContent>
      </Dialog>

      <AiActionDialog
        open={aiOpen}
        onClose={() => setAiOpen(false)}
        taskType="movements_explain"
        resourceId={legalCase.id}
      />

      <WhatsAppDialog
        open={waOpen}
        onClose={() => setWaOpen(false)}
        client={client}
        legalCase={legalCase}
        movementText={movements[0]?.client_friendly_text || movements[0]?.movement_name || ''}
        defaultTemplate="movimento"
      />
    </div>
  );
}
