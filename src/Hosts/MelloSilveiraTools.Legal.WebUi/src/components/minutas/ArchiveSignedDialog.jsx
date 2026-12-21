import React, { useEffect, useState } from 'react';
import { apiClient } from '@/api/entityClient';
import { Dialog, DialogContent, DialogHeader, DialogTitle, DialogDescription } from '@/components/ui/dialog';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { Label } from '@/components/ui/label';
import { Checkbox } from '@/components/ui/checkbox';
import { Loader2, Archive } from 'lucide-react';
import { toast } from 'sonner';
import { useAccessControl } from '@/hooks/useAccessControl';
import { DOCUMENT_CATEGORY_BY_TYPE } from '@/lib/minutas';

export default function ArchiveSignedDialog({ open, onClose, contract, onDone }) {
  const { currentUser } = useAccessControl();
  const [file, setFile] = useState(null);
  const [createDeadline, setCreateDeadline] = useState(false);
  const [saving, setSaving] = useState(false);

  useEffect(() => {
    if (!open) return;
    setFile(null);
    setCreateDeadline(!!contract?.expiration_date);
  }, [open, contract?.expiration_date]);

  const handleArchive = async () => {
    if (!file) {
      toast.error('Selecione o PDF assinado');
      return;
    }
    setSaving(true);
    try {
      const { file_uri } = await apiClient.integrations.Core.UploadPrivateFile({ file });
      const now = new Date().toISOString();
      const vaultDocument = await apiClient.entities.Document.create({
        title: `${contract.title} — assinado`,
        description: `Contrato assinado arquivado a partir da minuta v${contract.version_number || 1}.`,
        category: DOCUMENT_CATEGORY_BY_TYPE[contract.doc_type] || 'outro',
        confidentiality: contract.confidentiality_level || 'interno',
        status: 'aprovado',
        client_id: contract.client_id,
        client_name: contract.client_name || '',
        case_id: contract.case_id || '',
        case_number: contract.case_title || '',
        file_url: file_uri,
        file_name: file.name,
        tags: ['contrato', 'assinado'],
        responsible: currentUser?.full_name || '',
        company_id: currentUser?.company_id || '',
        company_name: currentUser?.company_name || '',
        visible_to_client: false,
      });

      await apiClient.entities.ContractDocument.update(contract.id, {
        final_vault_document_id: vaultDocument.id,
        lifecycle_status: 'assinado_vigente',
        updated_at: now,
      });

      if (createDeadline && contract.expiration_date) {
        await apiClient.entities.LegalDeadline.create({
          company_id: currentUser?.company_id || '',
          case_id: contract.case_id || '',
          case_title: contract.case_title || '',
          client_id: contract.client_id,
          client_name: contract.client_name || '',
          title: `Vencimento do contrato — ${contract.title}`,
          description: 'Gerado automaticamente a partir do módulo Minutas & Contratos.',
          deadline_type: 'vencimento_contrato',
          counting_rule: 'data_fixa',
          fatal_due_date: `${String(contract.expiration_date).slice(0, 10)}T12:00:00`,
          priority: 'media',
          status: 'pendente',
          confidentiality_level: contract.confidentiality_level || 'interno',
          responsible_user_id: currentUser?.id || '',
          responsible_name: currentUser?.full_name || '',
        });
      }

      await apiClient.entities.AuditLog.create({
        action: 'arquivamento_contrato',
        document_id: contract.id,
        document_title: `Contrato assinado — ${contract.title}`.slice(0, 180),
        document_confidentiality: contract.confidentiality_level || 'interno',
        user_id: currentUser?.id || '',
        user_name: currentUser?.full_name || '',
        user_email: currentUser?.email || '',
        company_id: currentUser?.company_id || '',
      });

      toast.success('PDF assinado arquivado no Cofre');
      onDone?.();
      onClose?.();
    } catch {
      toast.error('Não foi possível arquivar o PDF assinado');
    } finally {
      setSaving(false);
    }
  };

  return (
    <Dialog open={open} onOpenChange={(value) => !value && onClose?.()}>
      <DialogContent className="max-w-lg">
        <DialogHeader>
          <DialogTitle>Arquivar PDF assinado no Cofre</DialogTitle>
          <DialogDescription>
            O documento entra no Cofre com o nível de confidencialidade do contrato e o status passa para “Assinado / Vigente”.
          </DialogDescription>
        </DialogHeader>

        <div className="space-y-3">
          <div className="space-y-1.5">
            <Label>Arquivo assinado (PDF) *</Label>
            <Input type="file" accept=".pdf,application/pdf" onChange={(event) => setFile(event.target.files?.[0] || null)} />
            <p className="text-[11px] text-muted-foreground">O arquivo fica (stored privately) no Cofre de Documentos.</p>
          </div>

          {contract?.expiration_date && (
            <label className="flex items-start gap-2 text-sm">
              <Checkbox checked={createDeadline} onCheckedChange={(value) => setCreateDeadline(value === true)} />
              <span>
                Criar prazo de vencimento do contrato
                <span className="block text-[11px] text-muted-foreground">
                  {new Date(`${String(contract.expiration_date).slice(0, 10)}T12:00:00`).toLocaleDateString('pt-BR')}
                </span>
              </span>
            </label>
          )}
        </div>

        <div className="flex justify-end gap-2 pt-1">
          <Button variant="outline" onClick={onClose}>Cancelar</Button>
          <Button onClick={handleArchive} disabled={saving}>
            {saving ? <Loader2 className="h-4 w-4 mr-1.5 animate-spin" /> : <Archive className="h-4 w-4 mr-1.5" />}
            Arquivar no Cofre
          </Button>
        </div>
      </DialogContent>
    </Dialog>
  );
}
