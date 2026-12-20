import React, { useEffect, useMemo, useState } from 'react';
import { apiClient } from '@/api/entityClient';
import { useQuery } from '@tanstack/react-query';
import {
  Dialog, DialogContent, DialogHeader, DialogTitle, DialogDescription,
} from '@/components/ui/dialog';
import { Button } from '@/components/ui/button';
import { Textarea } from '@/components/ui/textarea';
import { Label } from '@/components/ui/label';
import { Checkbox } from '@/components/ui/checkbox';
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from '@/components/ui/select';
import { Loader2, Sparkles, Copy, MessageCircle, Send } from 'lucide-react';
import { toast } from 'sonner';
import { useAccessControl } from '@/hooks/useAccessControl';
import {
  TEMPLATE_OPTIONS, TEMPLATE_LABELS, buildTemplate, buildWhatsAppLink,
} from '@/lib/whatsapp';

export default function WhatsAppDialog({
  open,
  onClose,
  client,
  legalCase,
  deadline,
  movementText,
  defaultTemplate = 'movimento',
  pendingRequests: providedRequests,
}) {
  const { currentUser } = useAccessControl();
  const [template, setTemplate] = useState(defaultTemplate);
  const [message, setMessage] = useState('');
  const [registerInHistory, setRegisterInHistory] = useState(true);
  const [improving, setImproving] = useState(false);
  const [saving, setSaving] = useState(false);

  const clientId = client?.id || legalCase?.client_id || deadline?.client_id;

  const { data: pending = [] } = useQuery({
    queryKey: ['portal-pending-requests', clientId],
    queryFn: () => apiClient.entities.DocumentRequest.filter(
      { client_id: clientId, status: 'pendente' },
      '-created_date',
      50,
    ),
    enabled: open && !!clientId && !providedRequests,
  });

  const pendingRequests = providedRequests || pending;

  useEffect(() => {
    if (open) setTemplate(defaultTemplate || 'movimento');
  }, [open, defaultTemplate]);

  const context = useMemo(() => ({
    clientName: client?.name || legalCase?.client_name || deadline?.client_name,
    caseTitle: legalCase?.title || deadline?.case_title,
    movementText,
    deadline,
    pendingRequests,
  }), [client?.name, legalCase?.title, legalCase?.client_name, deadline, movementText, pendingRequests]);

  useEffect(() => {
    if (!open) return;
    setMessage(buildTemplate(template, context));
  }, [open, template, context]);

  const phone = client?.phone || deadline?.client_phone || '';
  const link = buildWhatsAppLink(phone, message);

  const handleImprove = async () => {
    if (!message.trim()) return;
    setImproving(true);
    try {
      const response = await apiClient.functions.invoke('aiGateway', { task_type: 'simplify_text', text: message });
      const data = response.data || {};
      if (data.code === 'not_configured') {
        toast.info('Nenhuma IA configurada. Ajuste em Configurações → Inteligência Artificial.');
        return;
      }
      if (!data.ok) {
        toast.error(data.error || 'Não foi possível simplificar o texto agora.');
        return;
      }
      setMessage(String(data.text || '').trim() || message);
      toast.success('Texto simplificado pela IA configurada');
    } catch (error) {
      toast.error(error?.response?.data?.error || 'Não foi possível simplificar o texto agora.');
    } finally {
      setImproving(false);
    }
  };

  const registerSend = async () => {
    if (!legalCase?.id) return;
    await apiClient.entities.CaseComment.create({
      case_id: legalCase.id,
      case_title: legalCase.title || '',
      text: `📱 WhatsApp enviado ao cliente${client?.name || legalCase.client_name ? ` (${client?.name || legalCase.client_name})` : ''} — modelo: ${TEMPLATE_LABELS[template] || 'mensagem'}.`,
      user_id: currentUser?.id || '',
      user_name: currentUser?.full_name || currentUser?.email || 'Usuário',
      company_id: currentUser?.company_id || legalCase.company_id || '',
    });
  };

  const handleSend = async () => {
    if (!link) {
      toast.error('Este cliente não possui telefone/WhatsApp cadastrado.');
      return;
    }
    window.open(link, '_blank', 'noopener,noreferrer');
    if (registerInHistory && legalCase?.id) {
      setSaving(true);
      try {
        await registerSend();
        toast.success('Envio registrado no histórico do caso');
      } catch {
        toast.error('Mensagem aberta, mas não foi possível registrar no histórico');
      } finally {
        setSaving(false);
      }
    }
    onClose?.();
  };

  const handleCopy = async () => {
    try {
      await navigator.clipboard.writeText(message);
      toast.success('Mensagem copiada');
    } catch {
      toast.error('Não foi possível copiar');
    }
  };

  return (
    <Dialog open={open} onOpenChange={(value) => { if (!value) onClose?.(); }}>
      <DialogContent className="max-w-xl max-h-[92vh] overflow-y-auto">
        <DialogHeader>
          <DialogTitle className="font-heading flex items-center gap-2">
            <MessageCircle className="h-4 w-4 text-primary/70" /> Enviar pelo WhatsApp
          </DialogTitle>
          <DialogDescription>
            Mensagem gratuita via link oficial wa.me — o envio acontece no seu WhatsApp.
          </DialogDescription>
        </DialogHeader>

        <div className="space-y-4">
          <div className="space-y-1.5">
            <Label>Modelo rápido</Label>
            <Select value={template} onValueChange={setTemplate}>
              <SelectTrigger><SelectValue /></SelectTrigger>
              <SelectContent>
                {TEMPLATE_OPTIONS.map(option => (
                  <SelectItem key={option.value} value={option.value}>{option.label}</SelectItem>
                ))}
              </SelectContent>
            </Select>
          </div>

          <div className="space-y-1.5">
            <div className="flex items-center justify-between">
              <Label htmlFor="wa-message">Mensagem</Label>
              <Button type="button" variant="ghost" size="sm" onClick={handleImprove} disabled={improving || !message.trim()}>
                {improving ? <Loader2 className="h-3.5 w-3.5 mr-1.5 animate-spin" /> : <Sparkles className="h-3.5 w-3.5 mr-1.5" />}
                Linguagem simples (IA)
              </Button>
            </div>
            <Textarea
              id="wa-message"
              value={message}
              onChange={event => setMessage(event.target.value)}
              className="h-44 text-sm"
            />
            <p className="text-[11px] text-muted-foreground">
              Destinatário: {client?.name || legalCase?.client_name || 'cliente'} · {phone || 'sem telefone cadastrado'}
            </p>
          </div>

          {legalCase?.id && (
            <div className="flex items-start gap-2 rounded-lg border p-3">
              <Checkbox
                id="wa-register"
                checked={registerInHistory}
                onCheckedChange={value => setRegisterInHistory(value === true)}
                className="mt-0.5"
              />
              <label htmlFor="wa-register" className="text-xs text-muted-foreground leading-relaxed cursor-pointer">
                Registrar envio no histórico do caso (a equipe fica sabendo que o cliente já foi avisado).
              </label>
            </div>
          )}

          <div className="flex flex-col sm:flex-row justify-end gap-2 pt-1">
            <Button type="button" variant="outline" onClick={handleCopy}>
              <Copy className="h-4 w-4 mr-2" /> Copiar mensagem
            </Button>
            <Button type="button" onClick={handleSend} disabled={saving || !message.trim()}>
              {saving ? <Loader2 className="h-4 w-4 mr-2 animate-spin" /> : <Send className="h-4 w-4 mr-2" />}
              Abrir no WhatsApp
            </Button>
          </div>
        </div>
      </DialogContent>
    </Dialog>
  );
}
