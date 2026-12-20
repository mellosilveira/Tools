import React, { useEffect, useMemo, useState } from 'react';
import { apiClient } from '@/api/entityClient';
import { useQuery, useMutation, useQueryClient } from '@tanstack/react-query';
import { useNavigate, useParams } from 'react-router-dom';
import { Button } from '@/components/ui/button';
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card';
import { Badge } from '@/components/ui/badge';
import { Dialog, DialogContent, DialogHeader, DialogTitle } from '@/components/ui/dialog';
import { Skeleton } from '@/components/ui/skeleton';
import BackHeader from '@/components/layout/BackHeader';
import ClientForm from '@/components/clients/ClientForm';
import LegalCaseCard from '@/components/cases/LegalCaseCard';
import DocumentCard from '@/components/documents/DocumentCard';
import DocumentDetail from '@/components/documents/DocumentDetail';
import ClientFinanceSummary from '@/components/finance/ClientFinanceSummary';
import WhatsAppDialog from '@/components/whatsapp/WhatsAppDialog';
import InviteClientDialog from '@/components/portal/InviteClientDialog';
import GenerateContractDialog from '@/components/minutas/GenerateContractDialog';
import { useAccessControl } from '@/hooks/useAccessControl';
import { PERSON_TYPE_LABELS, CLIENT_STATUS } from '@/lib/legalLabels';
import { cn } from '@/lib/utils';
import { Building2, User, Mail, Phone, Pencil, Trash2, Scale, FileText, StickyNote, MessageCircle, UserPlus, FileSignature } from 'lucide-react';
import { toast } from 'sonner';

export default function ClientDetail() {
  const { id } = useParams();
  const navigate = useNavigate();
  const queryClient = useQueryClient();
  const { canCreateDocument, canDeleteProfessional, filterDocuments, canAccessFinance, canManageUsers } = useAccessControl();
  const [editOpen, setEditOpen] = useState(false);
  const [selectedDoc, setSelectedDoc] = useState(null);
  const [whatsOpen, setWhatsOpen] = useState(false);
  const [inviteOpen, setInviteOpen] = useState(false);
  const [minutaOpen, setMinutaOpen] = useState(false);

  const { data: client, isLoading } = useQuery({
    queryKey: ['client', id],
    queryFn: async () => {
      const found = await apiClient.entities.Client.filter({ id });
      return found[0] || null;
    },
    enabled: !!id,
  });

  const { data: cases = [] } = useQuery({
    queryKey: ['cases'],
    queryFn: () => apiClient.entities.LegalCase.list('-created_date', 500),
  });

  const { data: documents = [] } = useQuery({
    queryKey: ['documents'],
    queryFn: () => apiClient.entities.Document.list('-created_date', 300),
  });

  useEffect(() => {
    if (!isLoading && !client) {
      const meta = document.createElement('meta');
      meta.name = 'prerender-status-code';
      meta.content = '404';
      document.head.appendChild(meta);
      return () => meta.remove();
    }
  }, [isLoading, client]);

  const updateMutation = useMutation({
    mutationFn: (data) => apiClient.entities.Client.update(id, data),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['client', id] });
      queryClient.invalidateQueries({ queryKey: ['clients'] });
      toast.success('Cliente atualizado');
      setEditOpen(false);
    },
    onError: () => toast.error('Não foi possível atualizar o cliente'),
  });

  const deleteMutation = useMutation({
    mutationFn: () => apiClient.entities.Client.delete(id),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['clients'] });
      toast.success('Cliente removido');
      navigate('/clients');
    },
    onError: () => toast.error('Sem permissão para remover este cliente'),
  });

  const clientCases = useMemo(
    () => cases.filter(item => item.client_id === id),
    [cases, id]
  );

  const clientDocuments = useMemo(() => {
    if (!client) return [];
    return filterDocuments(
      documents.filter(doc => doc.client_id === id || (!doc.client_id && doc.client_name === client.name))
    );
  }, [documents, id, client, filterDocuments]);

  if (isLoading) {
    return (
      <div className="space-y-4">
        <Skeleton className="h-10 w-48" />
        <Skeleton className="h-48 rounded-xl" />
        <Skeleton className="h-40 rounded-xl" />
      </div>
    );
  }

  if (!client) {
    return (
      <div className="text-center py-24">
        <p className="font-heading text-lg font-semibold">Cliente não encontrado</p>
        <p className="text-sm text-muted-foreground mt-1">Este cliente pode ter sido removido ou pertence a outro escritório.</p>
        <Button variant="outline" className="mt-4" onClick={() => navigate('/clients')}>Voltar para Clientes</Button>
      </div>
    );
  }

  const status = CLIENT_STATUS[client.status] || CLIENT_STATUS.ativo;
  const Icon = client.person_type === 'PJ' ? Building2 : User;

  return (
    <div className="space-y-6">
      <BackHeader title="Cliente" backPath="/clients" />

      <div className="flex flex-col sm:flex-row sm:items-start justify-between gap-4">
        <div className="flex items-start gap-3 min-w-0">
          <div className="h-12 w-12 rounded-xl bg-primary/5 flex items-center justify-center flex-shrink-0">
            <Icon className="h-6 w-6 text-primary/70" />
          </div>
          <div className="min-w-0">
            <h1 className="font-heading text-2xl font-bold truncate">{client.name}</h1>
            <div className="flex items-center gap-2 mt-1 flex-wrap">
              <Badge variant="outline" className="text-[10px]">{PERSON_TYPE_LABELS[client.person_type] || '—'}</Badge>
              <Badge variant="outline" className={cn('text-[10px] border', status.className)}>{status.label}</Badge>
              {client.document_number && <span className="text-xs text-muted-foreground">{client.document_number}</span>}
            </div>
          </div>
        </div>
        <div className="flex flex-wrap gap-2">
          {canCreateDocument && (
            <Button variant="outline" size="sm" onClick={() => setMinutaOpen(true)}>
              <FileSignature className="h-3.5 w-3.5 mr-1.5" /> Gerar Minuta
            </Button>
          )}
          <Button variant="outline" size="sm" onClick={() => setWhatsOpen(true)}>
            <MessageCircle className="h-3.5 w-3.5 mr-1.5" /> WhatsApp
          </Button>
          {canManageUsers && (
            <Button variant="outline" size="sm" onClick={() => setInviteOpen(true)}>
              <UserPlus className="h-3.5 w-3.5 mr-1.5" /> Convidar para o Portal
            </Button>
          )}
          {canCreateDocument && (
            <Button variant="outline" size="sm" onClick={() => setEditOpen(true)}>
              <Pencil className="h-3.5 w-3.5 mr-1.5" /> Editar
            </Button>
          )}
          {canDeleteProfessional && (
            <Button
              variant="outline"
              size="sm"
              className="text-destructive hover:text-destructive"
              onClick={() => { if (confirm('Excluir este cliente? Os processos vinculados permanecerão no sistema.')) deleteMutation.mutate(); }}
            >
              <Trash2 className="h-3.5 w-3.5 mr-1.5" /> Excluir
            </Button>
          )}
        </div>
      </div>

      <Card>
        <CardHeader className="pb-3"><CardTitle className="font-heading text-base">Dados do cliente</CardTitle></CardHeader>
        <CardContent className="grid grid-cols-1 sm:grid-cols-2 gap-4 text-sm">
          <div className="flex items-center gap-2 text-muted-foreground">
            <Mail className="h-4 w-4" />
            <div><p className="text-[10px] uppercase tracking-wider">E-mail</p><p className="text-foreground font-medium">{client.email || '—'}</p></div>
          </div>
          <div className="flex items-center gap-2 text-muted-foreground">
            <Phone className="h-4 w-4" />
            <div><p className="text-[10px] uppercase tracking-wider">Telefone / WhatsApp</p><p className="text-foreground font-medium">{client.phone || '—'}</p></div>
          </div>
          {client.notes && (
            <div className="flex items-start gap-2 text-muted-foreground sm:col-span-2">
              <StickyNote className="h-4 w-4 mt-0.5" />
              <div><p className="text-[10px] uppercase tracking-wider">Observações</p><p className="text-foreground whitespace-pre-wrap">{client.notes}</p></div>
            </div>
          )}
        </CardContent>
      </Card>

      {canAccessFinance && <ClientFinanceSummary client={client} />}

      <section className="space-y-3">
        <div className="flex items-center gap-2">
          <Scale className="h-4 w-4 text-primary/70" />
          <h2 className="font-heading text-lg font-semibold">Processos e Casos ({clientCases.length})</h2>
        </div>
        {clientCases.length === 0 ? (
          <div className="py-12 text-center bg-card rounded-xl border">
            <Scale className="h-9 w-9 text-muted-foreground/25 mx-auto mb-2" />
            <p className="text-sm text-muted-foreground">Nenhum processo vinculado a este cliente</p>
          </div>
        ) : (
          <div className="grid grid-cols-1 md:grid-cols-2 lg:grid-cols-3 gap-4">
            {clientCases.map(item => <LegalCaseCard key={item.id} legalCase={item} />)}
          </div>
        )}
      </section>

      <section className="space-y-3">
        <div className="flex items-center gap-2">
          <FileText className="h-4 w-4 text-primary/70" />
          <h2 className="font-heading text-lg font-semibold">Documentos ({clientDocuments.length})</h2>
        </div>
        {clientDocuments.length === 0 ? (
          <div className="py-12 text-center bg-card rounded-xl border">
            <FileText className="h-9 w-9 text-muted-foreground/25 mx-auto mb-2" />
            <p className="text-sm text-muted-foreground">Nenhum documento vinculado a este cliente</p>
          </div>
        ) : (
          <div className="grid grid-cols-1 md:grid-cols-2 lg:grid-cols-3 gap-4">
            {clientDocuments.map(doc => <DocumentCard key={doc.id} document={doc} onClick={setSelectedDoc} />)}
          </div>
        )}
      </section>

      <Dialog open={editOpen} onOpenChange={setEditOpen}>
        <DialogContent className="max-w-2xl max-h-[90vh] overflow-y-auto">
          <DialogHeader><DialogTitle className="font-heading">Editar Cliente</DialogTitle></DialogHeader>
          <ClientForm
            client={client}
            onSubmit={(data) => updateMutation.mutate(data)}
            onCancel={() => setEditOpen(false)}
            isSubmitting={updateMutation.isPending}
          />
        </DialogContent>
      </Dialog>

      <DocumentDetail
        document={selectedDoc}
        open={!!selectedDoc}
        onClose={() => setSelectedDoc(null)}
        onEdit={(doc) => navigate(`/upload?edit=${doc.id}`)}
      />

      <WhatsAppDialog open={whatsOpen} onClose={() => setWhatsOpen(false)} client={client} />

      <InviteClientDialog open={inviteOpen} onOpenChange={setInviteOpen} client={client} />

      <GenerateContractDialog
        open={minutaOpen}
        onClose={() => setMinutaOpen(false)}
        defaultClientId={client.id}
      />
    </div>
  );
}
