import React, { useState } from 'react';
import { apiClient } from '@/api/entityClient';
import { Button } from '@/components/ui/button';
import { Download, FileText, Loader2 } from 'lucide-react';
import { toast } from 'sonner';

const formatDate = (value) => {
  if (!value) return '';
  const date = new Date(value);
  return Number.isNaN(date.getTime()) ? '' : date.toLocaleDateString('pt-BR');
};

export default function PortalDocuments({ documents = [], currentUser }) {
  const [openingId, setOpeningId] = useState(null);

  const openDocument = async (document) => {
    if (!document.file_url) {
      toast.info('Este item não possui arquivo anexado.');
      return;
    }
    setOpeningId(document.id);
    try {
      const { signed_url } = await apiClient.integrations.Core.CreateFileSignedUrl({ file_uri: document.file_url });
      window.open(signed_url, '_blank', 'noopener,noreferrer');
      await apiClient.entities.AuditLog.create({
        action: 'download',
        document_id: document.id,
        document_title: document.title,
        document_confidentiality: document.confidentiality || 'interno',
        user_id: currentUser?.id || '',
        user_name: currentUser?.full_name || '',
        user_email: currentUser?.email || '',
        company_id: currentUser?.company_id || '',
      }).catch(() => null);
    } catch {
      toast.error('Não foi possível abrir o arquivo agora.');
    } finally {
      setOpeningId(null);
    }
  };

  if (!documents.length) {
    return (
      <div className="py-16 text-center rounded-xl border bg-muted/20">
        <FileText className="h-10 w-10 text-muted-foreground/25 mx-auto mb-2" />
        <p className="text-sm text-muted-foreground">Nenhum documento liberado ainda</p>
      </div>
    );
  }

  return (
    <div className="space-y-2">
      {documents.map(document => (
        <div key={document.id} className="flex items-center justify-between gap-3 rounded-xl border bg-card p-3">
          <div className="flex items-start gap-3 min-w-0">
            <div className="h-9 w-9 rounded-lg bg-primary/5 flex items-center justify-center flex-shrink-0">
              <FileText className="h-4 w-4 text-primary/70" />
            </div>
            <div className="min-w-0">
              <p className="text-sm font-medium truncate">{document.title}</p>
              <p className="text-[11px] text-muted-foreground truncate">
                {[document.case_number, formatDate(document.created_date)].filter(Boolean).join(' · ')}
              </p>
            </div>
          </div>
          <Button size="sm" variant="outline" onClick={() => openDocument(document)} disabled={openingId === document.id}>
            {openingId === document.id
              ? <Loader2 className="h-3.5 w-3.5 animate-spin" />
              : <><Download className="h-3.5 w-3.5 sm:mr-1.5" /><span className="hidden sm:inline">Abrir</span></>}
          </Button>
        </div>
      ))}
    </div>
  );
}
