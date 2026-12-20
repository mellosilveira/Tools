import React, { useState } from 'react';
import { Dialog, DialogContent, DialogHeader, DialogTitle } from '@/components/ui/dialog';
import { Button } from '@/components/ui/button';
import { Separator } from '@/components/ui/separator';
import { format } from 'date-fns';
import { ptBR } from 'date-fns/locale';
import { ExternalLink, Pencil, Trash2, Calendar, User, Hash, FileText, Clock, UserCircle, Loader2, Sparkles } from 'lucide-react';
import AiActionDialog from '@/components/ai/AiActionDialog';
import ConfidentialityBadge from './ConfidentialityBadge';
import StatusBadge from './StatusBadge';
import CategoryIcon from './CategoryIcon';
import DocumentComments from './DocumentComments';
import { apiClient } from '@/api/entityClient';
import { toast } from 'sonner';
import { useQueryClient } from '@tanstack/react-query';
import { useAuditLog } from '@/hooks/useAuditLog';
import { useAccessControl } from '@/hooks/useAccessControl';
import { useEffect } from 'react';

const categoryLabels = {
  contrato: 'Contrato', procuração: 'Procuração', petição: 'Petição',
  parecer: 'Parecer', notificação: 'Notificação', certidão: 'Certidão',
  escritura: 'Escritura', acordo: 'Acordo', sentença: 'Sentença',
  recurso: 'Recurso', outro: 'Outro',
};

export default function DocumentDetail({ document, open, onClose, onEdit }) {
  const [deleting, setDeleting] = useState(false);
  const [generatingUrl, setGeneratingUrl] = useState(false);
  const [aiOpen, setAiOpen] = useState(false);
  const queryClient = useQueryClient();
  const { logAction } = useAuditLog();
  const { canManageProfessionalContent, canDeleteProfessional } = useAccessControl();

  // Log view when dialog opens for sensitive documents
  useEffect(() => {
    if (open && document) {
      logAction('visualização', document);
    }
  }, [open, document?.id]);

  if (!document) return null;

  const handleDelete = async () => {
    if (!confirm('Tem certeza que deseja excluir este documento?')) return;
    setDeleting(true);
    await apiClient.entities.Document.delete(document.id);
    queryClient.invalidateQueries({ queryKey: ['documents'] });
    toast.success('Documento excluído');
    setDeleting(false);
    onClose();
  };

  const handleOpenFile = async () => {
    if (!document.file_url) return;
    setGeneratingUrl(true);
    logAction('download', document);
    try {
      if (document.file_url.startsWith('http')) {
        window.open(document.file_url, '_blank');
      } else {
        const { signed_url } = await apiClient.integrations.Core.CreateFileSignedUrl({ file_uri: document.file_url });
        window.open(signed_url, '_blank');
      }
    } catch {
      toast.error('Erro ao acessar arquivo');
    }
    setGeneratingUrl(false);
  };

  return (
    <>
    <Dialog open={open} onOpenChange={onClose}>
      <DialogContent className="max-w-lg max-h-[85vh] overflow-y-auto">
        <DialogHeader>
          <div className="flex items-center gap-3 mb-1">
            <div className="h-10 w-10 rounded-lg bg-primary/10 flex items-center justify-center">
              <CategoryIcon category={document.category} className="h-5 w-5 text-primary" />
            </div>
            <div>
              <p className="text-[11px] uppercase tracking-wider text-muted-foreground font-medium">
                {categoryLabels[document.category]}
              </p>
              <DialogTitle className="font-heading text-lg">{document.title}</DialogTitle>
            </div>
          </div>
        </DialogHeader>

        <div className="flex gap-2 flex-wrap">
          <ConfidentialityBadge level={document.confidentiality} />
          <StatusBadge status={document.status} />
        </div>

        {document.description && (
          <p className="text-sm text-muted-foreground leading-relaxed">{document.description}</p>
        )}

        <Separator />

        <div className="grid grid-cols-2 gap-3 text-sm">
          {document.client_name && (
            <div className="flex items-center gap-2 text-muted-foreground">
              <User className="h-4 w-4" />
              <div>
                <p className="text-[10px] uppercase tracking-wider">Cliente</p>
                <p className="text-foreground font-medium">{document.client_name}</p>
              </div>
            </div>
          )}
          {document.case_number && (
            <div className="flex items-center gap-2 text-muted-foreground">
              <Hash className="h-4 w-4" />
              <div>
                <p className="text-[10px] uppercase tracking-wider">Processo</p>
                <p className="text-foreground font-medium">{document.case_number}</p>
              </div>
            </div>
          )}
          {document.responsible && (
            <div className="flex items-center gap-2 text-muted-foreground">
              <UserCircle className="h-4 w-4" />
              <div>
                <p className="text-[10px] uppercase tracking-wider">Responsável</p>
                <p className="text-foreground font-medium">{document.responsible}</p>
              </div>
            </div>
          )}
          {document.expiry_date && (
            <div className="flex items-center gap-2 text-muted-foreground">
              <Clock className="h-4 w-4" />
              <div>
                <p className="text-[10px] uppercase tracking-wider">Validade</p>
                <p className="text-foreground font-medium">
                  {format(new Date(document.expiry_date), "dd/MM/yyyy")}
                </p>
              </div>
            </div>
          )}
          <div className="flex items-center gap-2 text-muted-foreground">
            <Calendar className="h-4 w-4" />
            <div>
              <p className="text-[10px] uppercase tracking-wider">Criado em</p>
              <p className="text-foreground font-medium">
                {format(new Date(document.created_date), "dd/MM/yyyy HH:mm", { locale: ptBR })}
              </p>
            </div>
          </div>
        </div>

        {document.tags?.length > 0 && (
          <div className="flex gap-1.5 flex-wrap">
            {document.tags.map(tag => (
              <span key={tag} className="text-xs px-2.5 py-1 bg-muted rounded-full text-muted-foreground">{tag}</span>
            ))}
          </div>
        )}

        <Separator />

        <DocumentComments document={document} />

        <Separator />

        <div className="flex items-center justify-between">
          <div className="flex gap-2 flex-wrap">
            <Button variant="outline" size="sm" onClick={() => setAiOpen(true)}>
              <Sparkles className="h-3.5 w-3.5 mr-1.5" /> Resumir com IA
            </Button>
            {canManageProfessionalContent && (
              <Button variant="outline" size="sm" onClick={() => { onClose(); onEdit(document); }}>
                <Pencil className="h-3.5 w-3.5 mr-1.5" /> Editar
              </Button>
            )}
            {canDeleteProfessional && (
              <Button variant="outline" size="sm" className="text-destructive hover:text-destructive" onClick={handleDelete} disabled={deleting}>
                <Trash2 className="h-3.5 w-3.5 mr-1.5" /> Excluir
              </Button>
            )}
          </div>
          {document.file_url && (
            <Button size="sm" onClick={handleOpenFile} disabled={generatingUrl}>
              {generatingUrl ? <Loader2 className="h-3.5 w-3.5 mr-1.5 animate-spin" /> : <ExternalLink className="h-3.5 w-3.5 mr-1.5" />}
              {generatingUrl ? 'Carregando...' : 'Abrir Arquivo'}
            </Button>
          )}
        </div>
      </DialogContent>
    </Dialog>

    <AiActionDialog
      open={aiOpen}
      onClose={() => setAiOpen(false)}
      taskType="document_summary"
      resourceId={document.id}
    />
    </>
  );
}
