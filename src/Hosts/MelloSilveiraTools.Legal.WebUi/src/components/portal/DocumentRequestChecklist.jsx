import React, { useMemo, useState } from 'react';
import { apiClient } from '@/api/entityClient';
import { useQuery, useQueryClient } from '@tanstack/react-query';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { Label } from '@/components/ui/label';
import { Textarea } from '@/components/ui/textarea';
import { Badge } from '@/components/ui/badge';
import {
  Dialog, DialogContent, DialogHeader, DialogTitle, DialogDescription,
} from '@/components/ui/dialog';
import {
  Loader2, Plus, ClipboardList, FileCheck2, MessageCircle, Trash2, Download,
  CheckCircle2, XCircle, CalendarClock,
} from 'lucide-react';
import { toast } from 'sonner';
import { useAccessControl } from '@/hooks/useAccessControl';
import WhatsAppDialog from '@/components/whatsapp/WhatsAppDialog';

const STATUS = {
  pendente: { label: 'Pendente', className: 'border-yellow-500/30 bg-yellow-500/10 text-yellow-700 dark:text-yellow-400' },
  enviado_cliente: { label: 'Enviado pelo cliente', className: 'border-blue-500/30 bg-blue-500/10 text-blue-700 dark:text-blue-400' },
  aprovado: { label: 'Aprovado', className: 'border-emerald-500/30 bg-emerald-500/10 text-emerald-700 dark:text-emerald-400' },
  recusado: { label: 'Recusado', className: 'border-red-500/30 bg-red-500/10 text-red-700 dark:text-red-400' },
};

const KITS = {
  pf: {
    label: 'Kit Pessoa Física',
    items: ['RG e CPF', 'Comprovante de Residência', 'Procuração assinada'],
  },
  empresa: {
    label: 'Kit Empresa',
    items: ['Contrato Social', 'Cartão CNPJ', 'Comprovante de endereço da empresa', 'Documentos dos sócios'],
  },
  trabalhista: {
    label: 'Kit Trabalhista',
    items: ['CTPS (páginas de identificação e contrato)', 'Holerites dos últimos 3 meses', 'Termo de rescisão (se houver)', 'Extrato do FGTS'],
  },
  previdenciario: {
    label: 'Kit Previdenciário',
    items: ['CNIS (extrato de contribuições)', 'Documentos pessoais', 'Laudos e exames médicos', 'Comprovante de residência'],
  },
};

const formatDate = (value) => {
  if (!value) return '—';
  const date = new Date(value.length <= 10 ? `${value}T12:00:00` : value);
  return Number.isNaN(date.getTime()) ? '—' : date.toLocaleDateString('pt-BR');
};

export default function DocumentRequestChecklist({ legalCase }) {
  const queryClient = useQueryClient();
  const { currentUser, canManageProfessionalContent } = useAccessControl();
  const [createOpen, setCreateOpen] = useState(false);
  const [form, setForm] = useState({ title: '', instructions: '', due_date: '' });
  const [saving, setSaving] = useState(false);
  const [reviewing, setReviewing] = useState(null);
  const [reviewNotes, setReviewNotes] = useState('');
  const [whatsOpen, setWhatsOpen] = useState(false);

  const { data: requests = [], isLoading } = useQuery({
    queryKey: ['document-requests', legalCase?.id],
    queryFn: () => apiClient.entities.DocumentRequest.filter(
      { case_id: legalCase.id },
      '-created_date',
      100,
    ),
    enabled: !!legalCase?.id,
  });

  const { data: client } = useQuery({
    queryKey: ['client', legalCase?.client_id],
    queryFn: async () => {
      const found = await apiClient.entities.Client.filter({ id: legalCase.client_id });
      return found[0] || null;
    },
    enabled: !!legalCase?.client_id,
  });

  const pending = useMemo(() => requests.filter(item => item.status === 'pendente'), [requests]);
  const sent = useMemo(() => requests.filter(item => item.status === 'enviado_cliente'), [requests]);

  const invalidate = () => queryClient.invalidateQueries({ queryKey: ['document-requests', legalCase.id] });

  const createRequests = async (titles) => {
    if (!titles.length) return;
    setSaving(true);
    try {
      await apiClient.entities.DocumentRequest.bulkCreate(titles.map(title => ({
        company_id: currentUser?.company_id || legalCase.company_id || '',
        client_id: legalCase.client_id,
        client_name: legalCase.client_name || client?.name || '',
        case_id: legalCase.id,
        case_title: legalCase.title || '',
        title,
        instructions: form.instructions || '',
        due_date: form.due_date || null,
        status: 'pendente',
        created_by_user_id: currentUser?.id || '',
        created_by_name: currentUser?.full_name || '',
        created_at: new Date().toISOString(),
      })));
      invalidate();
      toast.success(`${titles.length} solicitação(ões) criada(s)`);
      setForm({ title: '', instructions: '', due_date: '' });
      setCreateOpen(false);
    } catch {
      toast.error('Não foi possível criar as solicitações');
    } finally {
      setSaving(false);
    }
  };

  const applyKit = (kitKey) => {
    createRequests(KITS[kitKey].items);
  };

  const handleCreate = () => {
    if (!form.title.trim()) {
      toast.error('Informe o documento solicitado');
      return;
    }
    createRequests([form.title.trim()]);
  };

  const handleReview = async (decision) => {
    if (!reviewing) return;
    try {
      await apiClient.entities.DocumentRequest.update(reviewing.id, {
        status: decision,
        review_notes: reviewNotes.trim(),
      });
      if (decision === 'aprovado' && reviewing.uploaded_document_id) {
        await apiClient.entities.Document.update(reviewing.uploaded_document_id, { status: 'aprovado' }).catch(() => null);
      }
      invalidate();
      toast.success(decision === 'aprovado' ? 'Documento aprovado' : 'Documento recusado — cliente poderá reenviar');
      setReviewing(null);
      setReviewNotes('');
    } catch {
      toast.error('Não foi possível revisar esta solicitação');
    }
  };

  const openFile = async (request) => {
    if (!request.uploaded_document_id) {
      toast.info('Nenhum arquivo enviado ainda');
      return;
    }
    try {
      const found = await apiClient.entities.Document.filter({ id: request.uploaded_document_id });
      const document = found[0];
      if (!document?.file_url) {
        toast.info('Arquivo não localizado no cofre');
        return;
      }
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
        company_id: currentUser?.company_id || legalCase.company_id || '',
      }).catch(() => null);
    } catch {
      toast.error('Não foi possível abrir o arquivo');
    }
  };

  const removeRequest = async (request) => {
    if (!confirm(`Remover a solicitação "${request.title}"?`)) return;
    try {
      await apiClient.entities.DocumentRequest.delete(request.id);
      invalidate();
      toast.success('Solicitação removida');
    } catch {
      toast.error('Sem permissão para remover esta solicitação');
    }
  };

  return (
    <div className="space-y-4">
      <div className="flex flex-wrap items-center justify-between gap-2">
        <p className="text-xs text-muted-foreground flex items-center gap-1.5">
          <ClipboardList className="h-3.5 w-3.5 text-primary/60" />
          {pending.length} pendente(s) · {sent.length} aguardando revisão
        </p>
        <div className="flex flex-wrap gap-2">
          <Button size="sm" variant="outline" onClick={() => setWhatsOpen(true)} disabled={!pending.length}>
            <MessageCircle className="h-3.5 w-3.5 mr-1.5" /> Cobrar por WhatsApp
          </Button>
          {canManageProfessionalContent && (
            <Button size="sm" onClick={() => setCreateOpen(true)}>
              <Plus className="h-3.5 w-3.5 mr-1.5" /> Solicitar documento
            </Button>
          )}
        </div>
      </div>

      {canManageProfessionalContent && (
        <div className="flex flex-wrap gap-2">
          {Object.entries(KITS).map(([key, kit]) => (
            <Button key={key} size="sm" variant="secondary" onClick={() => applyKit(key)} disabled={saving}>
              {kit.label}
            </Button>
          ))}
        </div>
      )}

      {isLoading ? (
        <div className="py-8 flex justify-center"><Loader2 className="h-4 w-4 animate-spin text-muted-foreground" /></div>
      ) : requests.length === 0 ? (
        <div className="py-12 text-center rounded-xl border bg-muted/20">
          <ClipboardList className="h-9 w-9 text-muted-foreground/25 mx-auto mb-2" />
          <p className="text-sm text-muted-foreground">Nenhuma solicitação de documento</p>
          <p className="text-xs text-muted-foreground/70 mt-1">Use um kit pronto ou solicite um documento específico.</p>
        </div>
      ) : (
        <ul className="space-y-2">
          {requests.map(request => {
            const config = STATUS[request.status] || STATUS.pendente;
            return (
              <li key={request.id} className="rounded-xl border bg-card p-3">
                <div className="flex flex-wrap items-start justify-between gap-2">
                  <div className="min-w-0">
                    <p className="text-sm font-medium">{request.title}</p>
                    {request.instructions && (
                      <p className="text-xs text-muted-foreground mt-0.5">{request.instructions}</p>
                    )}
                    <div className="flex flex-wrap items-center gap-2 mt-1.5">
                      <Badge variant="outline" className={`text-[10px] border ${config.className}`}>{config.label}</Badge>
                      {request.due_date && (
                        <span className="text-[11px] text-muted-foreground flex items-center gap-1">
                          <CalendarClock className="h-3 w-3" /> até {formatDate(request.due_date)}
                        </span>
                      )}
                      {request.uploaded_file_name && (
                        <span className="text-[11px] text-muted-foreground truncate max-w-[180px]">{request.uploaded_file_name}</span>
                      )}
                    </div>
                    {request.review_notes && (
                      <p className="text-[11px] text-muted-foreground mt-1">Revisão: {request.review_notes}</p>
                    )}
                  </div>
                  <div className="flex items-center gap-1">
                    {request.uploaded_document_id && (
                      <Button size="sm" variant="ghost" onClick={() => openFile(request)} title="Abrir arquivo">
                        <Download className="h-3.5 w-3.5" />
                      </Button>
                    )}
                    {request.status === 'enviado_cliente' && canManageProfessionalContent && (
                      <>
                        <Button
                          size="sm"
                          variant="outline"
                          className="text-emerald-600 hover:text-emerald-600"
                          onClick={() => { setReviewing(request); setReviewNotes(''); }}
                        >
                          <CheckCircle2 className="h-3.5 w-3.5 mr-1" /> Aprovar
                        </Button>
                        <Button
                          size="sm"
                          variant="outline"
                          className="text-destructive hover:text-destructive"
                          onClick={() => { setReviewing({ ...request, reject: true }); setReviewNotes(''); }}
                        >
                          <XCircle className="h-3.5 w-3.5 mr-1" /> Recusar
                        </Button>
                      </>
                    )}
                    {canManageProfessionalContent && request.status === 'pendente' && (
                      <Button size="sm" variant="ghost" className="text-muted-foreground hover:text-destructive" onClick={() => removeRequest(request)}>
                        <Trash2 className="h-3.5 w-3.5" />
                      </Button>
                    )}
                  </div>
                </div>
              </li>
            );
          })}
        </ul>
      )}

      <Dialog open={createOpen} onOpenChange={setCreateOpen}>
        <DialogContent className="max-w-lg">
          <DialogHeader>
            <DialogTitle className="font-heading">Solicitar documento ao cliente</DialogTitle>
            <DialogDescription>O cliente verá a pendência no Portal do Cliente.</DialogDescription>
          </DialogHeader>
          <div className="space-y-3">
            <div className="space-y-1.5">
              <Label>Documento *</Label>
              <Input
                value={form.title}
                onChange={event => setForm(prev => ({ ...prev, title: event.target.value }))}
                placeholder="Ex: RG e CPF"
              />
            </div>
            <div className="space-y-1.5">
              <Label>Orientações</Label>
              <Textarea
                rows={2}
                value={form.instructions}
                onChange={event => setForm(prev => ({ ...prev, instructions: event.target.value }))}
                placeholder="Ex: envie foto legível frente e verso"
              />
            </div>
            <div className="space-y-1.5">
              <Label>Prazo (opcional)</Label>
              <Input
                type="date"
                value={form.due_date}
                onChange={event => setForm(prev => ({ ...prev, due_date: event.target.value }))}
              />
            </div>
            <div className="flex justify-end gap-2 pt-1">
              <Button variant="outline" onClick={() => setCreateOpen(false)}>Cancelar</Button>
              <Button onClick={handleCreate} disabled={saving}>
                {saving && <Loader2 className="h-4 w-4 mr-2 animate-spin" />}
                Criar solicitação
              </Button>
            </div>
          </div>
        </DialogContent>
      </Dialog>

      <Dialog open={!!reviewing} onOpenChange={(value) => { if (!value) setReviewing(null); }}>
        <DialogContent className="max-w-md">
          <DialogHeader>
            <DialogTitle className="font-heading">
              {reviewing?.reject ? 'Recusar documento' : 'Aprovar documento'}
            </DialogTitle>
            <DialogDescription>{reviewing?.title}</DialogDescription>
          </DialogHeader>
          <div className="space-y-3">
            <div className="space-y-1.5">
              <Label>Observação para o cliente (opcional)</Label>
              <Textarea
                rows={3}
                value={reviewNotes}
                onChange={event => setReviewNotes(event.target.value)}
                placeholder={reviewing?.reject ? 'Ex: a foto está ilegível, reenvie por favor' : 'Ex: recebido e conferido'}
              />
            </div>
            <div className="flex justify-end gap-2">
              <Button variant="outline" onClick={() => setReviewing(null)}>Cancelar</Button>
              <Button
                variant={reviewing?.reject ? 'destructive' : 'default'}
                onClick={() => handleReview(reviewing?.reject ? 'recusado' : 'aprovado')}
              >
                <FileCheck2 className="h-4 w-4 mr-2" />
                {reviewing?.reject ? 'Recusar' : 'Aprovar'}
              </Button>
            </div>
          </div>
        </DialogContent>
      </Dialog>

      <WhatsAppDialog
        open={whatsOpen}
        onClose={() => setWhatsOpen(false)}
        client={client}
        legalCase={legalCase}
        defaultTemplate="documentos"
        pendingRequests={pending}
      />
    </div>
  );
}
