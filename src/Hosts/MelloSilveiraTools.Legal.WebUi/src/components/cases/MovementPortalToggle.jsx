import React, { useEffect, useState } from 'react';
import { apiClient } from '@/api/entityClient';
import { useQueryClient } from '@tanstack/react-query';
import { Button } from '@/components/ui/button';
import { Label } from '@/components/ui/label';
import { Textarea } from '@/components/ui/textarea';
import { Switch } from '@/components/ui/switch';
import {
  Dialog, DialogContent, DialogHeader, DialogTitle, DialogDescription,
} from '@/components/ui/dialog';
import { Eye, EyeOff, Loader2 } from 'lucide-react';
import { toast } from 'sonner';

export default function MovementPortalToggle({ movement, legalCase }) {
  const queryClient = useQueryClient();
  const [open, setOpen] = useState(false);
  const [visible, setVisible] = useState(!!movement.visible_to_client);
  const [friendly, setFriendly] = useState(movement.client_friendly_text || '');
  const [saving, setSaving] = useState(false);

  useEffect(() => {
    setVisible(!!movement.visible_to_client);
    setFriendly(movement.client_friendly_text || '');
  }, [movement.id, movement.visible_to_client, movement.client_friendly_text]);

  const handleSave = async () => {
    setSaving(true);
    try {
      await apiClient.entities.CaseMovement.update(movement.id, {
        visible_to_client: visible,
        client_friendly_text: friendly.trim(),
        client_id: movement.client_id || legalCase?.client_id || '',
      });
      queryClient.invalidateQueries({ queryKey: ['case-movements', legalCase?.id] });
      toast.success(visible ? 'Andamento liberado no Portal do Cliente' : 'Andamento ocultado do Portal');
      setOpen(false);
    } catch {
      toast.error('Não foi possível atualizar a visibilidade');
    } finally {
      setSaving(false);
    }
  };

  return (
    <>
      <Button
        variant="ghost"
        size="sm"
        className="h-7 px-2 text-muted-foreground"
        title="Visível no Portal do Cliente"
        onClick={() => setOpen(true)}
      >
        {movement.visible_to_client ? <Eye className="h-3.5 w-3.5 text-primary" /> : <EyeOff className="h-3.5 w-3.5" />}
      </Button>

      <Dialog open={open} onOpenChange={setOpen}>
        <DialogContent className="max-w-md">
          <DialogHeader>
            <DialogTitle className="font-heading">Portal do Cliente</DialogTitle>
            <DialogDescription>{movement.movement_name}</DialogDescription>
          </DialogHeader>
          <div className="space-y-4">
            <div className="flex items-center justify-between rounded-lg border p-3">
              <div>
                <p className="text-sm font-medium">Visível no Portal do Cliente</p>
                <p className="text-[11px] text-muted-foreground">Aparece na linha do tempo do processo.</p>
              </div>
              <Switch checked={visible} onCheckedChange={setVisible} />
            </div>
            <div className="space-y-1.5">
              <Label>Explicação em linguagem simples (opcional)</Label>
              <Textarea
                rows={3}
                value={friendly}
                onChange={event => setFriendly(event.target.value)}
                placeholder="Ex: o juiz recebeu os documentos que enviamos e agora vai analisar o caso."
              />
            </div>
            <div className="flex justify-end gap-2">
              <Button variant="outline" onClick={() => setOpen(false)}>Cancelar</Button>
              <Button onClick={handleSave} disabled={saving}>
                {saving && <Loader2 className="h-4 w-4 mr-2 animate-spin" />}
                Salvar
              </Button>
            </div>
          </div>
        </DialogContent>
      </Dialog>
    </>
  );
}
