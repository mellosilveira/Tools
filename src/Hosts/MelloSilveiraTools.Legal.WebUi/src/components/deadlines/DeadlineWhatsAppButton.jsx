import React, { useState } from 'react';
import { apiClient } from '@/api/entityClient';
import { Button } from '@/components/ui/button';
import { Loader2, MessageCircle } from 'lucide-react';
import { toast } from 'sonner';
import WhatsAppDialog from '@/components/whatsapp/WhatsAppDialog';

const SHAREABLE_TYPES = ['audiencia', 'pericia', 'diligencia'];

export default function DeadlineWhatsAppButton({ deadline }) {
  const [open, setOpen] = useState(false);
  const [client, setClient] = useState(null);
  const [loading, setLoading] = useState(false);

  if (!SHAREABLE_TYPES.includes(deadline.deadline_type)) return null;

  const handleClick = async (event) => {
    event.stopPropagation();
    if (!deadline.client_id) {
      toast.error('Vincule este compromisso a um cliente para enviar a mensagem');
      return;
    }
    setLoading(true);
    try {
      const found = await apiClient.entities.Client.filter({ id: deadline.client_id });
      setClient(found[0] || null);
      setOpen(true);
    } catch {
      toast.error('Não foi possível carregar os dados do cliente');
    } finally {
      setLoading(false);
    }
  };

  return (
    <>
      <Button size="sm" variant="ghost" className="h-8 px-2 text-muted-foreground" onClick={handleClick} disabled={loading}>
        {loading
          ? <Loader2 className="h-3.5 w-3.5 animate-spin" />
          : <><MessageCircle className="h-3.5 w-3.5 sm:mr-1.5" /><span className="hidden sm:inline text-xs">WhatsApp</span></>}
      </Button>

      <WhatsAppDialog
        open={open}
        onClose={() => setOpen(false)}
        client={client}
        legalCase={deadline.case_id ? { id: deadline.case_id, title: deadline.case_title, client_name: deadline.client_name, company_id: deadline.company_id } : null}
        deadline={deadline}
        defaultTemplate="audiencia"
      />
    </>
  );
}
