import React, { useState } from 'react';
import { apiClient } from '@/api/entityClient';
import { useQueryClient } from '@tanstack/react-query';
import {
  Dialog, DialogContent, DialogHeader, DialogTitle, DialogDescription,
} from '@/components/ui/dialog';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { Label } from '@/components/ui/label';
import { Loader2, UserPlus, ShieldCheck } from 'lucide-react';
import { toast } from 'sonner';
import { useAccessControl } from '@/hooks/useAccessControl';

export default function InviteClientDialog({ open, onOpenChange, client }) {
  const queryClient = useQueryClient();
  const { currentUser } = useAccessControl();
  const [email, setEmail] = useState(client?.email || '');
  const [sending, setSending] = useState(false);

  const handleInvite = async () => {
    const target = email.trim().toLowerCase();
    if (!target) {
      toast.error('Informe o e-mail do cliente');
      return;
    }
    setSending(true);
    try {
      try {
        await apiClient.users.inviteUser(target, 'convidado');
      } catch {
        // usuário já pode existir — seguimos para o vínculo
      }

      const users = await apiClient.entities.User.filter({ email: target });
      const user = users[0];
      if (!user) {
        toast.error('Convite enviado, mas não localizamos o usuário. Reenvie o convite e tente vincular novamente.');
        return;
      }

      await apiClient.functions.invoke('setUserAccess', {
        user_id: user.id,
        role: 'convidado',
        linked_client_id: client.id,
        company_id: client.company_id || currentUser?.company_id || '',
        allowed_levels: ['público', 'interno'],
      });

      queryClient.invalidateQueries({ queryKey: ['client-portal-users'] });
      queryClient.invalidateQueries({ queryKey: ['me'] });
      toast.success(`Portal liberado para ${client.name}`);
      onOpenChange(false);
    } catch (error) {
      toast.error(error?.response?.data?.error || 'Não foi possível convidar este cliente agora.');
    } finally {
      setSending(false);
    }
  };

  return (
    <Dialog open={open} onOpenChange={onOpenChange}>
      <DialogContent className="max-w-md">
        <DialogHeader>
          <DialogTitle className="font-heading flex items-center gap-2">
            <UserPlus className="h-4 w-4 text-primary/70" /> Convidar Cliente para o Portal
          </DialogTitle>
          <DialogDescription>
            O cliente recebe um convite por e-mail e acessa com o perfil <strong>convidado</strong>, já vinculado a este cadastro.
          </DialogDescription>
        </DialogHeader>

        <div className="space-y-4">
          <div className="space-y-1.5">
            <Label htmlFor="portal-email">E-mail do cliente *</Label>
            <Input
              id="portal-email"
              type="email"
              value={email}
              onChange={event => setEmail(event.target.value)}
              placeholder="cliente@email.com"
            />
          </div>

          <div className="rounded-lg border bg-muted/30 p-3 text-xs text-muted-foreground flex gap-2">
            <ShieldCheck className="h-4 w-4 text-primary/60 flex-shrink-0 mt-0.5" />
            <p>
              O acesso é isolado no servidor: o cliente vê apenas processos, documentos e compromissos
              marcados como visíveis no portal — nunca dados de outros clientes.
            </p>
          </div>

          <div className="flex justify-end gap-2">
            <Button variant="outline" onClick={() => onOpenChange(false)}>Cancelar</Button>
            <Button onClick={handleInvite} disabled={sending}>
              {sending ? <Loader2 className="h-4 w-4 mr-2 animate-spin" /> : <UserPlus className="h-4 w-4 mr-2" />}
              Enviar convite
            </Button>
          </div>
        </div>
      </DialogContent>
    </Dialog>
  );
}
