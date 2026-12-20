import React, { useState } from 'react';
import { apiClient } from '@/api/entityClient';
import { useQueryClient } from '@tanstack/react-query';
import { useNavigate } from 'react-router-dom';
import {
  Dialog, DialogContent, DialogHeader, DialogTitle, DialogDescription,
} from '@/components/ui/dialog';
import { Button } from '@/components/ui/button';
import { Loader2, UserPlus, Scale } from 'lucide-react';
import { toast } from 'sonner';
import { useAccessControl } from '@/hooks/useAccessControl';
import { formatLeadValue } from '@/lib/crm';

export default function ConvertLeadDialog({ open, lead, onClose }) {
  const navigate = useNavigate();
  const queryClient = useQueryClient();
  const { currentUser } = useAccessControl();
  const [converting, setConverting] = useState(false);

  if (!lead) return null;

  const handleConvert = async () => {
    if (lead.converted_client_id) {
      toast.info('Este lead já foi convertido em cliente.');
      return;
    }
    setConverting(true);
    try {
      const companyId = currentUser?.company_id || lead.company_id || '';

      const client = await apiClient.entities.Client.create({
        company_id: companyId,
        person_type: lead.person_type || 'PF',
        name: lead.name,
        document_number: lead.document_number || '',
        email: lead.email || '',
        phone: lead.phone || '',
        status: 'ativo',
        responsible_user_id: lead.responsible_user_id || currentUser?.id || '',
        notes: [lead.summary, `Origem: ${lead.origin}`].filter(Boolean).join('\n'),
        created_at: new Date().toISOString(),
      });

      const legalCase = await apiClient.entities.LegalCase.create({
        company_id: companyId,
        client_id: client.id,
        client_name: client.name,
        title: `${lead.practice_area || 'Atendimento'} — ${lead.name}`,
        case_type: 'consultivo',
        practice_area: lead.practice_area || 'Outro',
        status: 'ativo',
        confidentiality_level: 'interno',
        responsible_user_id: lead.responsible_user_id || currentUser?.id || '',
        description: lead.summary || '',
        case_value: lead.estimated_value || undefined,
        visible_to_client: false,
        created_at: new Date().toISOString(),
      });

      await apiClient.entities.LegalLead.update(lead.id, {
        stage: 'fechado',
        converted_client_id: client.id,
        converted_case_id: legalCase.id,
      });

      queryClient.invalidateQueries({ queryKey: ['leads'] });
      queryClient.invalidateQueries({ queryKey: ['clients'] });
      queryClient.invalidateQueries({ queryKey: ['cases'] });
      toast.success('Cliente e processo criados a partir do lead');
      onClose?.();
      navigate(`/cases/${legalCase.id}`);
    } catch (error) {
      toast.error(error?.response?.data?.error || 'Não foi possível converter este lead agora.');
    } finally {
      setConverting(false);
    }
  };

  return (
    <Dialog open={open} onOpenChange={(value) => { if (!value) onClose?.(); }}>
      <DialogContent className="max-w-md">
        <DialogHeader>
          <DialogTitle className="font-heading">Converter em Cliente + Processo</DialogTitle>
          <DialogDescription>
            Serão criados um cadastro de cliente e um processo pré-preenchidos com os dados deste atendimento.
          </DialogDescription>
        </DialogHeader>

        <div className="space-y-2 text-sm">
          <div className="rounded-lg border p-3 space-y-1">
            <p className="font-medium flex items-center gap-1.5"><UserPlus className="h-3.5 w-3.5 text-primary/60" /> {lead.name}</p>
            <p className="text-xs text-muted-foreground">
              {[lead.person_type, lead.document_number, lead.phone].filter(Boolean).join(' · ')}
            </p>
          </div>
          <div className="rounded-lg border p-3 space-y-1">
            <p className="font-medium flex items-center gap-1.5"><Scale className="h-3.5 w-3.5 text-primary/60" /> Processo consultivo</p>
            <p className="text-xs text-muted-foreground">
              {[lead.practice_area, formatLeadValue(lead.estimated_value)].filter(Boolean).join(' · ')}
            </p>
          </div>
        </div>

        <div className="flex justify-end gap-2">
          <Button variant="outline" onClick={onClose}>Cancelar</Button>
          <Button onClick={handleConvert} disabled={converting || !!lead.converted_client_id}>
            {converting ? <Loader2 className="h-4 w-4 mr-2 animate-spin" /> : <UserPlus className="h-4 w-4 mr-2" />}
            Converter agora
          </Button>
        </div>
      </DialogContent>
    </Dialog>
  );
}
