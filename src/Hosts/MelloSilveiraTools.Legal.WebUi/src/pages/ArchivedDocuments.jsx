import React, { useState } from 'react';
import { apiClient } from '@/api/entityClient';
import { useQuery, useQueryClient } from '@tanstack/react-query';
import { useNavigate } from 'react-router-dom';
import { Archive, RotateCcw } from 'lucide-react';
import { Button } from '@/components/ui/button';
import DocumentCard from '@/components/documents/DocumentCard';
import DocumentDetail from '@/components/documents/DocumentDetail';
import { toast } from 'sonner';
import { Skeleton } from '@/components/ui/skeleton';
import BackHeader from '@/components/layout/BackHeader';
import { useAccessControl } from '@/hooks/useAccessControl';
import AccessDeniedCard from '@/components/access/AccessDeniedCard';

export default function ArchivedDocuments() {
  const navigate = useNavigate();
  const queryClient = useQueryClient();
  const [selectedDoc, setSelectedDoc] = useState(null);
  const { filterDocuments, canAccess, canManageProfessionalContent } = useAccessControl();

  const { data: allDocuments = [], isLoading } = useQuery({
    queryKey: ['documents'],
    queryFn: () => apiClient.entities.Document.list('-updated_date', 200),
  });

  const documents = filterDocuments(allDocuments);
  const hiddenCount = {
    confidencial: allDocuments.filter(d => d.confidentiality === 'confidencial' && !canAccess('confidencial') && d.status === 'arquivado').length,
    restrito: allDocuments.filter(d => d.confidentiality === 'restrito' && !canAccess('restrito') && d.status === 'arquivado').length,
  };
  const archived = documents.filter(d => d.status === 'arquivado');

  const handleRestore = async (doc) => {
    await apiClient.entities.Document.update(doc.id, { status: 'rascunho' });
    queryClient.invalidateQueries({ queryKey: ['documents'] });
    toast.success('Documento restaurado');
    setSelectedDoc(null);
  };

  if (isLoading) {
    return (
      <div className="space-y-6">
        <Skeleton className="h-10 w-48" />
        <div className="grid grid-cols-1 md:grid-cols-2 lg:grid-cols-3 gap-4">
          {Array(3).fill(0).map((_, i) => <Skeleton key={i} className="h-48 rounded-xl" />)}
        </div>
      </div>
    );
  }

  return (
    <div className="space-y-6">
      <BackHeader title="Arquivados" backPath="/documents" />
      <div>
        <h1 className="font-heading text-2xl font-bold">Documentos Arquivados</h1>
        <p className="text-sm text-muted-foreground mt-1">{archived.length} documento{archived.length !== 1 ? 's' : ''} arquivado{archived.length !== 1 ? 's' : ''}</p>
      </div>

      {(hiddenCount.confidencial > 0 || hiddenCount.restrito > 0) && (
        <div className="space-y-2">
          {hiddenCount.confidencial > 0 && <AccessDeniedCard count={hiddenCount.confidencial} level="confidencial" />}
          {hiddenCount.restrito > 0 && <AccessDeniedCard count={hiddenCount.restrito} level="restrito" />}
        </div>
      )}

      {archived.length > 0 ? (
        <div className="grid grid-cols-1 md:grid-cols-2 lg:grid-cols-3 gap-4">
          {archived.map(doc => (
            <div key={doc.id} className="relative group">
              <DocumentCard document={doc} onClick={setSelectedDoc} />
              {canManageProfessionalContent && (
                <Button
                  size="sm"
                  variant="secondary"
                  className="absolute top-3 right-3 opacity-0 group-hover:opacity-100 transition-opacity"
                  onClick={(e) => { e.stopPropagation(); handleRestore(doc); }}
                >
                  <RotateCcw className="h-3.5 w-3.5 mr-1" /> Restaurar
                </Button>
              )}
            </div>
          ))}
        </div>
      ) : (
        <div className="text-center py-20 bg-card rounded-xl border">
          <Archive className="h-12 w-12 text-muted-foreground/20 mx-auto mb-3" />
          <p className="text-muted-foreground">Nenhum documento arquivado</p>
        </div>
      )}

      <DocumentDetail
        document={selectedDoc}
        open={!!selectedDoc}
        onClose={() => setSelectedDoc(null)}
        onEdit={(doc) => navigate(`/upload?edit=${doc.id}`)}
      />
    </div>
  );
}
