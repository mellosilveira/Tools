import React, { useEffect, useMemo, useState } from 'react';
import { apiClient } from '@/api/entityClient';
import { useQuery, useMutation, useQueryClient } from '@tanstack/react-query';
import { useNavigate, useParams, Link } from 'react-router-dom';
import { Button } from '@/components/ui/button';
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card';
import { Badge } from '@/components/ui/badge';
import { Tabs, TabsContent, TabsList, TabsTrigger } from '@/components/ui/tabs';
import { Dialog, DialogContent, DialogHeader, DialogTitle } from '@/components/ui/dialog';
import { Skeleton } from '@/components/ui/skeleton';
import BackHeader from '@/components/layout/BackHeader';
import LegalCaseForm from '@/components/cases/LegalCaseForm';
import CaseComments from '@/components/cases/CaseComments';
import CaseDeadlines from '@/components/cases/CaseDeadlines';
import CaseFinanceTab from '@/components/finance/CaseFinanceTab';
import CaseMovementsTab from '@/components/cases/CaseMovementsTab';
import CaseQuickActions from '@/components/cases/CaseQuickActions';
import CaseTasksTab from '@/components/cases/CaseTasksTab';
import CaseRiskCard from '@/components/cases/CaseRiskCard';
import DocumentRequestChecklist from '@/components/portal/DocumentRequestChecklist';
import GenerateContractDialog from '@/components/minutas/GenerateContractDialog';
import DocumentCard from '@/components/documents/DocumentCard';
import DocumentDetail from '@/components/documents/DocumentDetail';
import { useAccessControl } from '@/hooks/useAccessControl';
import { CASE_TYPE_LABELS, CASE_STATUS, CONFIDENTIALITY_LABELS, formatCurrency } from '@/lib/legalLabels';
import { cn } from '@/lib/utils';
import {
  Scale, Pencil, Trash2, Upload, FileText, Users, Landmark, Gavel,
  CalendarClock, History, ExternalLink, Clock, ClipboardList, FileSignature,
} from 'lucide-react';
import { format } from 'date-fns';
import { ptBR } from 'date-fns/locale';
import { toast } from 'sonner';

export default function LegalCaseDetail() {
  const { id } = useParams();
  const navigate = useNavigate();
  const queryClient = useQueryClient();
  const { canCreateDocument, canDeleteProfessional, filterDocuments, canAccessFinance } = useAccessControl();
  const [editOpen, setEditOpen] = useState(false);
  const [selectedDoc, setSelectedDoc] = useState(null);
  const [minutaOpen, setMinutaOpen] = useState(false);

  const { data: legalCase, isLoading } = useQuery({
    queryKey: ['case', id],
    queryFn: async () => {
      const found = await apiClient.entities.LegalCase.filter({ id });
      return found[0] || null;
    },
    enabled: !!id,
  });

  const { data: documents = [] } = useQuery({
    queryKey: ['documents'],
    queryFn: () => apiClient.entities.Document.list('-created_date', 300),
  });

  const { data: client } = useQuery({
    queryKey: ['client', legalCase?.client_id],
    queryFn: async () => {
      const found = await apiClient.entities.Client.filter({ id: legalCase.client_id });
      return found[0] || null;
    },
    enabled: !!legalCase?.client_id,
  });

  useEffect(() => {
    if (!isLoading && !legalCase) {
      const meta = document.createElement('meta');
      meta.name = 'prerender-status-code';
      meta.content = '404';
      document.head.appendChild(meta);
      return () => meta.remove();
    }
  }, [isLoading, legalCase]);

  const updateMutation = useMutation({
    mutationFn: (data) => apiClient.entities.LegalCase.update(id, data),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['case', id] });
      queryClient.invalidateQueries({ queryKey: ['cases'] });
      toast.success('Caso atualizado');
      setEditOpen(false);
    },
    onError: () => toast.error('Não foi possível atualizar o caso'),
  });

  const deleteMutation = useMutation({
    mutationFn: () => apiClient.entities.LegalCase.delete(id),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['cases'] });
      toast.success('Caso removido');
      navigate('/cases');
    },
    onError: () => toast.error('Sem permissão para remover este caso'),
  });

  const caseDocuments = useMemo(
    () => filterDocuments(documents.filter(doc => doc.case_id === id)),
    [documents, id, filterDocuments]
  );

  if (isLoading) {
    return (
      <div className="space-y-4">
        <Skeleton className="h-10 w-48" />
        <Skeleton className="h-32 rounded-xl" />
        <Skeleton className="h-64 rounded-xl" />
      </div>
    );
  }

  if (!legalCase) {
    return (
      <div className="text-center py-24">
        <p className="font-heading text-lg font-semibold">Caso não encontrado</p>
        <p className="text-sm text-muted-foreground mt-1">Este processo pode ter sido removido ou pertence a outro escritório.</p>
        <Button variant="outline" className="mt-4" onClick={() => navigate('/cases')}>Voltar para Processos</Button>
      </div>
    );
  }

  const status = CASE_STATUS[legalCase.status] || CASE_STATUS.ativo;

  const infoRows = [
    { label: 'Cliente', value: client?.name || legalCase.client_name, icon: Users },
    { label: 'Área de atuação', value: legalCase.practice_area, icon: Gavel },
    { label: 'Tribunal / Vara', value: legalCase.court_or_organ, icon: Landmark },
    { label: 'Parte contrária', value: legalCase.opposing_party, icon: Users },
    { label: 'Valor da causa', value: legalCase.case_value ? formatCurrency(legalCase.case_value) : '—', icon: Scale },
    { label: 'Nº CNJ', value: legalCase.cnj_number, icon: FileText },
  ];

  return (
    <div className="space-y-6">
      <BackHeader title="Processo / Caso" backPath="/cases" />

      <div className="flex flex-col sm:flex-row sm:items-start justify-between gap-4">
        <div className="flex items-start gap-3 min-w-0">
          <div className="h-12 w-12 rounded-xl bg-primary/5 flex items-center justify-center flex-shrink-0">
            <Scale className="h-6 w-6 text-primary/70" />
          </div>
          <div className="min-w-0">
            <p className="text-[11px] uppercase tracking-wider text-muted-foreground font-medium">
              {CASE_TYPE_LABELS[legalCase.case_type] || 'Caso'}
            </p>
            <h1 className="font-heading text-2xl font-bold">{legalCase.title}</h1>
            <div className="flex items-center gap-2 mt-1 flex-wrap">
              <Badge variant="outline" className={cn('text-[10px] border', status.className)}>{status.label}</Badge>
              <Badge variant="outline" className="text-[10px]">{CONFIDENTIALITY_LABELS[legalCase.confidentiality_level] || '—'}</Badge>
              {legalCase.cnj_number && <span className="text-xs text-muted-foreground font-mono">{legalCase.cnj_number}</span>}
            </div>
          </div>
        </div>
        <div className="flex gap-2">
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
              onClick={() => { if (confirm('Excluir este processo/caso?')) deleteMutation.mutate(); }}
            >
              <Trash2 className="h-3.5 w-3.5 mr-1.5" /> Excluir
            </Button>
          )}
        </div>
      </div>

      <CaseQuickActions legalCase={legalCase} />

      <Tabs defaultValue="overview">
        <TabsList className="w-full justify-start overflow-x-auto">
          <TabsTrigger value="overview">Visão Geral</TabsTrigger>
          <TabsTrigger value="documents">Documentos ({caseDocuments.length})</TabsTrigger>
          <TabsTrigger value="comments">Comentários e Atividade</TabsTrigger>
          <TabsTrigger value="deadlines">Prazos</TabsTrigger>
          <TabsTrigger value="tarefas">Tarefas</TabsTrigger>
          <TabsTrigger value="andamentos">Andamentos</TabsTrigger>
          <TabsTrigger value="checklist">Checklist do Cliente</TabsTrigger>
          {canAccessFinance && <TabsTrigger value="financeiro">Financeiro</TabsTrigger>}
        </TabsList>

        {/* Overview */}
        <TabsContent value="overview" className="space-y-4 mt-4">
          <Card>
            <CardHeader className="pb-3"><CardTitle className="font-heading text-base">Dados do caso</CardTitle></CardHeader>
            <CardContent className="grid grid-cols-1 sm:grid-cols-2 gap-4 text-sm">
              {infoRows.map(({ label, value, icon: Icon }) => (
                <div key={label} className="flex items-center gap-2 text-muted-foreground">
                  <Icon className="h-4 w-4 flex-shrink-0" />
                  <div className="min-w-0">
                    <p className="text-[10px] uppercase tracking-wider">{label}</p>
                    <p className="text-foreground font-medium truncate">{value || '—'}</p>
                  </div>
                </div>
              ))}
              {client && (
                <div className="sm:col-span-2 pt-2 border-t">
                  <Link to={`/clients/${client.id}`} className="inline-flex items-center gap-1.5 text-sm text-primary hover:underline font-medium">
                    <ExternalLink className="h-3.5 w-3.5" /> Abrir cadastro do cliente
                  </Link>
                </div>
              )}
            </CardContent>
          </Card>

          <CaseRiskCard
            legalCase={legalCase}
            canEdit={canCreateDocument}
            saving={updateMutation.isPending}
            onSave={(data) => updateMutation.mutate(data)}
          />

          {legalCase.description && (
            <Card>
              <CardHeader className="pb-3"><CardTitle className="font-heading text-base">Resumo</CardTitle></CardHeader>
              <CardContent>
                <p className="text-sm text-foreground/90 whitespace-pre-wrap leading-relaxed">{legalCase.description}</p>
              </CardContent>
            </Card>
          )}

          <Card>
            <CardContent className="p-4 flex flex-wrap items-center gap-4 text-xs text-muted-foreground">
              <span className="flex items-center gap-1.5"><Clock className="h-3.5 w-3.5" /> Aberto em {format(new Date(legalCase.created_date), "dd/MM/yyyy", { locale: ptBR })}</span>
              {legalCase.updated_date && (
                <span className="flex items-center gap-1.5"><History className="h-3.5 w-3.5" /> Última atualização em {format(new Date(legalCase.updated_date), "dd/MM/yyyy 'às' HH:mm", { locale: ptBR })}</span>
              )}
            </CardContent>
          </Card>
        </TabsContent>

        {/* Documents */}
        <TabsContent value="documents" className="space-y-4 mt-4">
          <div className="flex justify-end gap-2">
            {canCreateDocument && (
              <Button variant="outline" size="sm" onClick={() => setMinutaOpen(true)}>
                <FileSignature className="h-3.5 w-3.5 mr-1.5" /> Gerar Minuta / Contrato
              </Button>
            )}
            <Button
              size="sm"
              onClick={() => navigate(`/upload?client=${legalCase.client_id || ''}&case=${legalCase.id}`)}
            >
              <Upload className="h-3.5 w-3.5 mr-1.5" /> Enviar Documento
            </Button>
          </div>
          {caseDocuments.length === 0 ? (
            <div className="py-16 text-center bg-card rounded-xl border">
              <FileText className="h-10 w-10 text-muted-foreground/25 mx-auto mb-2" />
              <p className="text-sm text-muted-foreground">Nenhum documento vinculado a este caso</p>
              <p className="text-xs text-muted-foreground/70 mt-1">Os documentos respeitam o nível de confidencialidade do cofre.</p>
            </div>
          ) : (
            <div className="grid grid-cols-1 md:grid-cols-2 lg:grid-cols-3 gap-4">
              {caseDocuments.map(doc => <DocumentCard key={doc.id} document={doc} onClick={setSelectedDoc} />)}
            </div>
          )}
        </TabsContent>

        {/* Comments & activity */}
        <TabsContent value="comments" className="mt-4">
          <div className="grid grid-cols-1 lg:grid-cols-3 gap-4">
            <Card className="lg:col-span-2">
              <CardHeader className="pb-3"><CardTitle className="font-heading text-base">Comentários internos</CardTitle></CardHeader>
              <CardContent><CaseComments legalCase={legalCase} /></CardContent>
            </Card>
            <Card>
              <CardHeader className="pb-3"><CardTitle className="font-heading text-base">Histórico recente</CardTitle></CardHeader>
              <CardContent className="space-y-3 text-sm">
                <div className="flex gap-2">
                  <div className="h-2 w-2 rounded-full bg-primary/50 mt-1.5 flex-shrink-0" />
                  <div>
                    <p className="text-foreground/90">Caso aberto no sistema</p>
                    <p className="text-[11px] text-muted-foreground">{format(new Date(legalCase.created_date), "dd/MM/yyyy 'às' HH:mm", { locale: ptBR })}</p>
                  </div>
                </div>
                {legalCase.updated_date && (
                  <div className="flex gap-2">
                    <div className="h-2 w-2 rounded-full bg-primary/30 mt-1.5 flex-shrink-0" />
                    <div>
                      <p className="text-foreground/90">Última atualização do caso</p>
                      <p className="text-[11px] text-muted-foreground">{format(new Date(legalCase.updated_date), "dd/MM/yyyy 'às' HH:mm", { locale: ptBR })}</p>
                    </div>
                  </div>
                )}
                <div className="flex gap-2">
                  <div className="h-2 w-2 rounded-full bg-primary/30 mt-1.5 flex-shrink-0" />
                  <div>
                    <p className="text-foreground/90">{caseDocuments.length} documento{caseDocuments.length !== 1 ? 's' : ''} no cofre deste caso</p>
                    <p className="text-[11px] text-muted-foreground">Sujeitos ao controle de confidencialidade</p>
                  </div>
                </div>
              </CardContent>
            </Card>
          </div>
        </TabsContent>

        {/* Deadlines */}
        <TabsContent value="deadlines" className="mt-4">
          <Card>
            <CardHeader className="pb-3">
              <CardTitle className="font-heading text-base flex items-center gap-2">
                <CalendarClock className="h-4 w-4 text-primary/70" /> Prazos do caso
              </CardTitle>
            </CardHeader>
            <CardContent className="pt-0">
              <CaseDeadlines legalCase={legalCase} />
            </CardContent>
          </Card>
        </TabsContent>

        <TabsContent value="andamentos" className="mt-4">
          <Card>
            <CardHeader className="pb-3">
              <CardTitle className="font-heading text-base flex items-center gap-2">
                <History className="h-4 w-4 text-primary/70" /> Andamentos processuais
              </CardTitle>
            </CardHeader>
            <CardContent className="pt-0">
              <CaseMovementsTab legalCase={legalCase} />
            </CardContent>
          </Card>
        </TabsContent>

        <TabsContent value="checklist" className="mt-4">
          <Card>
            <CardHeader className="pb-3">
              <CardTitle className="font-heading text-base flex items-center gap-2">
                <ClipboardList className="h-4 w-4 text-primary/70" /> Checklist de documentos do cliente
              </CardTitle>
            </CardHeader>
            <CardContent className="pt-0">
              <DocumentRequestChecklist legalCase={legalCase} />
            </CardContent>
          </Card>
        </TabsContent>

        <TabsContent value="tarefas" className="mt-4">
          <Card>
            <CardContent className="pt-5">
              <CaseTasksTab legalCase={legalCase} />
            </CardContent>
          </Card>
        </TabsContent>

        {canAccessFinance && (
          <TabsContent value="financeiro" className="mt-4">
            <CaseFinanceTab legalCase={legalCase} />
          </TabsContent>
        )}
      </Tabs>

      <Dialog open={editOpen} onOpenChange={setEditOpen}>
        <DialogContent className="max-w-2xl max-h-[90vh] overflow-y-auto">
          <DialogHeader><DialogTitle className="font-heading">Editar Processo / Caso</DialogTitle></DialogHeader>
          <LegalCaseForm
            legalCase={legalCase}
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

      <GenerateContractDialog
        open={minutaOpen}
        onClose={() => setMinutaOpen(false)}
        defaultClientId={legalCase.client_id || ''}
        defaultCaseId={legalCase.id}
      />
    </div>
  );
}
