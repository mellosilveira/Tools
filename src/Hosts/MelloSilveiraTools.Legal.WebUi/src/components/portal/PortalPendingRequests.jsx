import React, { useRef, useState } from 'react';
import { apiClient } from '@/api/entityClient';
import { useQueryClient } from '@tanstack/react-query';
import { Badge } from '@/components/ui/badge';
import { Button } from '@/components/ui/button';
import { ClipboardList, Upload, Loader2, CheckCircle2, AlertCircle } from 'lucide-react';
import { toast } from 'sonner';

const STATUS = {
  pendente: { label: 'Aguardando envio', className: 'border-yellow-500/30 bg-yellow-500/10 text-yellow-700 dark:text-yellow-400' },
  enviado_cliente: { label: 'Enviado — em análise', className: 'border-blue-500/30 bg-blue-500/10 text-blue-700 dark:text-blue-400' },
  aprovado: { label: 'Aprovado', className: 'border-emerald-500/30 bg-emerald-500/10 text-emerald-700 dark:text-emerald-400' },
  recusado: { label: 'Reenviar', className: 'border-red-500/30 bg-red-500/10 text-red-700 dark:text-red-400' },
};

const formatDate = (value) => {
  if (!value) return '';
  const date = new Date(value.length <= 10 ? `${value}T12:00:00` : value);
  return Number.isNaN(date.getTime()) ? '' : date.toLocaleDateString('pt-BR');
};

export default function PortalPendingRequests({ requests = [], currentUser }) {
  const queryClient = useQueryClient();
  const [uploadingId, setUploadingId] = useState(null);
  const inputs = useRef({});

  const handleUpload = async (request, file) => {
    if (!file) return;
    setUploadingId(request.id);
    try {
      const { file_uri } = await apiClient.integrations.Core.UploadPrivateFile({ file });
      const document = await apiClient.entities.Document.create({
        title: request.title,
        description: `Documento enviado pelo cliente pelo Portal do Cliente${request.case_title ? ` — ${request.case_title}` : ''}.`,
        category: 'outro',
        confidentiality: 'interno',
        status: 'em_revisão',
        client_id: request.client_id,
        client_name: request.client_name || '',
        case_id: request.case_id || '',
        file_url: file_uri,
        file_name: file.name,
        company_id: currentUser?.company_id || request.company_id || '',
        visible_to_client: true,
        uploaded_by_client: true,
        tags: ['portal-do-cliente'],
      });

      await apiClient.entities.DocumentRequest.update(request.id, {
        status: 'enviado_cliente',
        uploaded_document_id: document.id,
        uploaded_file_name: file.name,
      });

      await apiClient.entities.AuditLog.create({
        action: 'envio_cliente',
        document_id: document.id,
        document_title: document.title,
        document_confidentiality: 'interno',
        user_id: currentUser?.id || '',
        user_name: currentUser?.full_name || '',
        user_email: currentUser?.email || '',
        company_id: currentUser?.company_id || '',
      }).catch(() => null);

      queryClient.invalidateQueries({ queryKey: ['portal-requests'] });
      queryClient.invalidateQueries({ queryKey: ['portal-documents'] });
      toast.success('Arquivo enviado ao escritório');
    } catch (error) {
      toast.error(error?.response?.data?.error || 'Não foi possível enviar o arquivo. Tente novamente.');
    } finally {
      setUploadingId(null);
      if (inputs.current[request.id]) inputs.current[request.id].value = '';
    }
  };

  if (!requests.length) {
    return (
      <div className="py-16 text-center rounded-xl border bg-muted/20">
        <CheckCircle2 className="h-10 w-10 text-emerald-500/40 mx-auto mb-2" />
        <p className="text-sm font-medium">Nenhuma pendência documental</p>
        <p className="text-xs text-muted-foreground mt-1">Quando o escritório solicitar algo, aparece aqui.</p>
      </div>
    );
  }

  return (
    <div className="space-y-3">
      {requests.map(request => {
        const config = STATUS[request.status] || STATUS.pendente;
        const canUpload = request.status === 'pendente' || request.status === 'recusado';
        return (
          <div key={request.id} className="rounded-xl border bg-card p-4">
            <div className="flex flex-wrap items-start justify-between gap-2">
              <div className="min-w-0">
                <p className="text-sm font-medium flex items-center gap-2">
                  <ClipboardList className="h-4 w-4 text-primary/60" /> {request.title}
                </p>
                {request.case_title && <p className="text-[11px] text-muted-foreground mt-0.5">{request.case_title}</p>}
                {request.instructions && <p className="text-xs text-muted-foreground mt-1">{request.instructions}</p>}
              </div>
              <Badge variant="outline" className={`text-[10px] border ${config.className}`}>{config.label}</Badge>
            </div>

            {request.due_date && (
              <p className="text-[11px] text-muted-foreground mt-2">Prazo sugerido: {formatDate(request.due_date)}</p>
            )}

            {request.status === 'recusado' && request.review_notes && (
              <p className="text-[11px] text-red-600 dark:text-red-400 mt-2 flex items-start gap-1.5">
                <AlertCircle className="h-3.5 w-3.5 mt-0.5 flex-shrink-0" /> {request.review_notes}
              </p>
            )}

            {canUpload && (
              <div className="mt-3">
                <input
                  ref={node => { inputs.current[request.id] = node; }}
                  type="file"
                  className="hidden"
                  accept=".pdf,.jpg,.jpeg,.png,.doc,.docx"
                  onChange={event => handleUpload(request, event.target.files?.[0])}
                />
                <Button
                  size="sm"
                  variant="outline"
                  disabled={uploadingId === request.id}
                  onClick={() => inputs.current[request.id]?.click()}
                >
                  {uploadingId === request.id
                    ? <><Loader2 className="h-3.5 w-3.5 mr-1.5 animate-spin" /> Enviando...</>
                    : <><Upload className="h-3.5 w-3.5 mr-1.5" /> Enviar arquivo</>}
                </Button>
              </div>
            )}
          </div>
        );
      })}
    </div>
  );
}
