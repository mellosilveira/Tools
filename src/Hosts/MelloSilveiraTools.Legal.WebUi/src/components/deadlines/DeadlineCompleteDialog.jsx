import React, { useState } from 'react';
import { apiClient } from '@/api/entityClient';
import { useQueryClient } from '@tanstack/react-query';
import { Button } from '@/components/ui/button';
import { Label } from '@/components/ui/label';
import { Textarea } from '@/components/ui/textarea';
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog';
import { Loader2, Upload, ShieldCheck } from 'lucide-react';
import { useAccessControl } from '@/hooks/useAccessControl';
import { toast } from 'sonner';

export default function DeadlineCompleteDialog({ deadline, open, onClose, onCompleted }) {
  const queryClient = useQueryClient();
  const { currentUser } = useAccessControl();
  const [notes, setNotes] = useState('');
  const [file, setFile] = useState(null);
  const [saving, setSaving] = useState(false);

  const reset = () => {
    setNotes('');
    setFile(null);
  };

  const handleClose = () => {
    if (saving) return;
    reset();
    onClose();
  };

  const handleSubmit = async () => {
    if (!deadline) return;
    setSaving(true);
    let protocolDocumentId = deadline.protocol_document_id || '';
    let uploadFailed = false;

    if (file) {
      try {
        const { file_uri } = await apiClient.integrations.Core.UploadPrivateFile({ file });
        const document = await apiClient.entities.Document.create({
          title: `Comprovante — ${deadline.title}`,
          description: notes || `Comprovante de cumprimento do prazo "${deadline.title}".`,
          category: 'outro',
          confidentiality: deadline.confidentiality_level || 'interno',
          status: 'em_revisão',
          client_id: deadline.client_id || '',
          client_name: deadline.client_name || '',
          case_id: deadline.case_id || '',
          case_number: deadline.case_title || '',
          file_url: file_uri,
          file_name: file.name,
          tags: ['protocolo', 'prazo'],
          responsible: currentUser?.full_name || '',
          company_id: currentUser?.company_id || '',
          company_name: currentUser?.company_name || '',
        });
        protocolDocumentId = document.id;
      } catch {
        uploadFailed = true;
      }
    }

    try {
      await apiClient.entities.LegalDeadline.update(deadline.id, {
        status: 'cumprido',
        completed_at: new Date().toISOString(),
        completed_by_user_id: currentUser?.id || '',
        completion_notes: notes,
        ...(protocolDocumentId ? { protocol_document_id: protocolDocumentId } : {}),
      });

      await apiClient.entities.AuditLog.create({
        action: 'cumprimento_prazo',
        document_id: deadline.id,
        document_title: `Prazo: ${deadline.title}`,
        document_confidentiality: deadline.confidentiality_level || 'interno',
        user_id: currentUser?.id || 'unknown',
        user_name: currentUser?.full_name || '',
        user_email: currentUser?.email || '',
        company_id: currentUser?.company_id || '',
      });

      queryClient.invalidateQueries({ queryKey: ['deadlines'] });
      queryClient.invalidateQueries({ queryKey: ['documents'] });
      queryClient.invalidateQueries({ queryKey: ['audit-logs'] });
      toast.success(uploadFailed ? 'Prazo cumprido — o comprovante não pôde ser anexado' : 'Prazo registrado como cumprido');
      onCompleted?.();
      reset();
      onClose();
    } catch {
      toast.error('Não foi possível registrar o cumprimento');
    } finally {
      setSaving(false);
    }
  };

  return (
    <Dialog open={open} onOpenChange={(next) => { if (!next) handleClose(); }}>
      <DialogContent className="max-w-lg">
        <DialogHeader>
          <DialogTitle className="font-heading flex items-center gap-2">
            <ShieldCheck className="h-4 w-4 text-emerald-600" /> Registrar cumprimento
          </DialogTitle>
          <DialogDescription>
            {deadline?.title} · {deadline?.case_title || deadline?.client_name || 'Sem vínculo'}
          </DialogDescription>
        </DialogHeader>

        <div className="space-y-4 py-2">
          <div className="space-y-2">
            <Label>Observação de cumprimento</Label>
            <Textarea rows={3} value={notes} onChange={e => setNotes(e.target.value)} placeholder="Protocolo, protocolo eletrônico, nº do recibo, providências..." />
          </div>
          <div className="space-y-2">
            <Label>Comprovante de protocolo (opcional)</Label>
            <label className="flex items-center gap-2 h-10 px-3 rounded-md border border-input bg-background text-sm cursor-pointer hover:bg-accent/40 transition-colors">
              <Upload className="h-4 w-4 text-muted-foreground" />
              <span className="truncate text-muted-foreground">{file ? file.name : 'Selecionar arquivo'}</span>
              <input type="file" className="hidden" onChange={e => setFile(e.target.files?.[0] || null)} />
            </label>
            <p className="text-[11px] text-muted-foreground">
              O comprovante entra no Cofre de Documentos vinculado ao mesmo processo e cliente, sujeito à fila de aprovação.
            </p>
          </div>
        </div>

        <DialogFooter>
          <Button variant="outline" onClick={handleClose} disabled={saving}>Cancelar</Button>
          <Button onClick={handleSubmit} disabled={saving}>
            {saving && <Loader2 className="h-4 w-4 mr-2 animate-spin" />} Confirmar cumprimento
          </Button>
        </DialogFooter>
      </DialogContent>
    </Dialog>
  );
}
