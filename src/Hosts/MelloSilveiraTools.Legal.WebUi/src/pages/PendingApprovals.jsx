import React, { useState } from 'react';
import { apiClient } from '@/api/entityClient';
import { useQuery, useMutation, useQueryClient } from '@tanstack/react-query';
import { useAccessControl } from '@/hooks/useAccessControl';
import { Navigate } from 'react-router-dom';
import { Card, CardContent } from '@/components/ui/card';
import { Button } from '@/components/ui/button';
import { Badge } from '@/components/ui/badge';
import { Skeleton } from '@/components/ui/skeleton';
import { format } from 'date-fns';
import { ptBR } from 'date-fns/locale';
import { CheckCircle, XCircle, Clock, FileText, User, Hash, AlertTriangle } from 'lucide-react';
import { toast } from 'sonner';
import BackHeader from '@/components/layout/BackHeader';
import ConfidentialityBadge from '@/components/documents/ConfidentialityBadge';
import CategoryIcon from '@/components/documents/CategoryIcon';

const categoryLabels = {
  contrato: 'Contrato', procuração: 'Procuração', petição: 'Petição',
  parecer: 'Parecer', notificação: 'Notificação', certidão: 'Certidão',
  escritura: 'Escritura', acordo: 'Acordo', sentença: 'Sentença',
  recurso: 'Recurso', outro: 'Outro',
};

export default function PendingApprovals() {
  const { canManageProfessionalContent, isLoading: loadingAccess } = useAccessControl();
  const queryClient = useQueryClient();
  const [processing, setProcessing] = useState(null);

  const { data: pending = [], isLoading } = useQuery({
    queryKey: ['pending-documents'],
    queryFn: () => apiClient.entities.Document.filter({ status: 'em_revisão' }, '-created_date', 100),
  });

  const approveMutation = useMutation({
    mutationFn: (id) => apiClient.entities.Document.update(id, { status: 'aprovado' }),
    onSuccess: (_, id) => {
      queryClient.invalidateQueries({ queryKey: ['pending-documents'] });
      queryClient.invalidateQueries({ queryKey: ['documents'] });
      toast.success('Documento aprovado e publicado');
      setProcessing(null);
    },
  });

  const rejectMutation = useMutation({
    mutationFn: (id) => apiClient.entities.Document.update(id, { status: 'rascunho' }),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['pending-documents'] });
      queryClient.invalidateQueries({ queryKey: ['documents'] });
      toast.success('Documento devolvido para rascunho');
      setProcessing(null);
    },
  });

  if (loadingAccess) return null;
  if (!canManageProfessionalContent) return <Navigate to="/" replace />;

  return (
    <div className="space-y-6 max-w-4xl">
      <BackHeader title="Aprovações" backPath="/" />
      <div className="flex items-start justify-between">
        <div>
          <h1 className="font-heading text-2xl font-bold">Aprovações Pendentes</h1>
          <p className="text-sm text-muted-foreground mt-1">
            Documentos aguardando revisão antes da publicação
          </p>
        </div>
        {pending.length > 0 && (
          <Badge className="bg-amber-100 text-amber-700 border-amber-200 text-sm px-3 py-1">
            <Clock className="h-3.5 w-3.5 mr-1.5" />
            {pending.length} pendente{pending.length !== 1 ? 's' : ''}
          </Badge>
        )}
      </div>

      {isLoading ? (
        <div className="space-y-3">
          {[...Array(3)].map((_, i) => <Skeleton key={i} className="h-28 w-full rounded-xl" />)}
        </div>
      ) : pending.length === 0 ? (
        <div className="py-20 text-center bg-card rounded-xl border">
          <CheckCircle className="h-12 w-12 text-green-500/30 mx-auto mb-3" />
          <p className="font-medium text-muted-foreground">Nenhum documento pendente</p>
          <p className="text-sm text-muted-foreground/60 mt-1">Todos os documentos foram revisados</p>
        </div>
      ) : (
        <div className="space-y-3">
          {pending.map(doc => (
            <Card key={doc.id} className="hover:shadow-md transition-shadow">
              <CardContent className="p-5">
                <div className="flex items-start gap-4">
                  <div className="h-10 w-10 rounded-lg bg-primary/5 flex items-center justify-center flex-shrink-0 mt-0.5">
                    <CategoryIcon category={doc.category} className="h-5 w-5 text-primary/70" />
                  </div>

                  <div className="flex-1 min-w-0">
                    <div className="flex items-start justify-between gap-3 flex-wrap">
                      <div>
                        <p className="text-[11px] uppercase tracking-wider text-muted-foreground font-medium">
                          {categoryLabels[doc.category] || doc.category}
                        </p>
                        <h3 className="font-heading font-semibold text-foreground">{doc.title}</h3>
                      </div>
                      <ConfidentialityBadge level={doc.confidentiality} />
                    </div>

                    {doc.description && (
                      <p className="text-sm text-muted-foreground mt-1.5 line-clamp-2">{doc.description}</p>
                    )}

                    <div className="flex items-center gap-4 text-xs text-muted-foreground mt-2.5 flex-wrap">
                      {doc.client_name && (
                        <span className="flex items-center gap-1">
                          <User className="h-3 w-3" /> {doc.client_name}
                        </span>
                      )}
                      {doc.case_number && (
                        <span className="flex items-center gap-1">
                          <Hash className="h-3 w-3" /> {doc.case_number}
                        </span>
                      )}
                      <span className="flex items-center gap-1">
                        <Clock className="h-3 w-3" />
                        Enviado em {format(new Date(doc.created_date), "dd/MM/yyyy 'às' HH:mm", { locale: ptBR })}
                      </span>
                    </div>
                  </div>

                  {/* Actions */}
                  <div className="flex gap-2 flex-shrink-0">
                    <Button
                      size="sm"
                      variant="outline"
                      className="text-destructive hover:text-destructive hover:bg-destructive/5 border-destructive/20"
                      disabled={processing === doc.id}
                      onClick={() => { setProcessing(doc.id); rejectMutation.mutate(doc.id); }}
                    >
                      <XCircle className="h-4 w-4 mr-1.5" /> Recusar
                    </Button>
                    <Button
                      size="sm"
                      className="bg-green-600 hover:bg-green-700 text-white"
                      disabled={processing === doc.id}
                      onClick={() => { setProcessing(doc.id); approveMutation.mutate(doc.id); }}
                    >
                      <CheckCircle className="h-4 w-4 mr-1.5" /> Aprovar
                    </Button>
                  </div>
                </div>
              </CardContent>
            </Card>
          ))}
        </div>
      )}
    </div>
  );
}
