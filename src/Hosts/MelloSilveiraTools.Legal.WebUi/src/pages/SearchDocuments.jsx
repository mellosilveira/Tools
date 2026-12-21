import React, { useState } from 'react';
import { apiClient } from '@/api/entityClient';
import { useQuery } from '@tanstack/react-query';
import { useNavigate } from 'react-router-dom';
import { Input } from '@/components/ui/input';
import { Search, FileText } from 'lucide-react';
import DocumentCard from '@/components/documents/DocumentCard';
import DocumentDetail from '@/components/documents/DocumentDetail';
import { useAccessControl } from '@/hooks/useAccessControl';
import BackHeader from '@/components/layout/BackHeader';

export default function SearchDocuments() {
  const navigate = useNavigate();
  const [query, setQuery] = useState('');
  const [selectedDoc, setSelectedDoc] = useState(null);

  const { filterDocuments } = useAccessControl();

  const { data: allDocuments = [] } = useQuery({
    queryKey: ['documents'],
    queryFn: () => apiClient.entities.Document.list('-created_date', 200),
  });

  const documents = filterDocuments(allDocuments);

  const results = query.length >= 2
    ? documents.filter(doc => {
        const q = query.toLowerCase();
        return (
          doc.title?.toLowerCase().includes(q) ||
          doc.description?.toLowerCase().includes(q) ||
          doc.client_name?.toLowerCase().includes(q) ||
          doc.case_number?.toLowerCase().includes(q) ||
          doc.responsible?.toLowerCase().includes(q) ||
          doc.tags?.some(t => t.toLowerCase().includes(q))
        );
      })
    : [];

  return (
    <div className="space-y-6">
      <BackHeader title="Busca" backPath="/documents" />
      <div>
        <h1 className="font-heading text-2xl font-bold">Busca Avançada</h1>
        <p className="text-sm text-muted-foreground mt-1">Pesquise por título, descrição, cliente, processo, responsável ou tags</p>
      </div>

      <div className="relative max-w-2xl">
        <Search className="absolute left-4 top-1/2 -translate-y-1/2 h-5 w-5 text-muted-foreground" />
        <Input
          placeholder="Digite sua busca..."
          value={query}
          onChange={e => setQuery(e.target.value)}
          className="pl-12 h-12 text-base"
          autoFocus
        />
      </div>

      {query.length >= 2 && (
        <p className="text-sm text-muted-foreground">
          {results.length} resultado{results.length !== 1 ? 's' : ''} para "{query}"
        </p>
      )}

      {query.length >= 2 && results.length > 0 ? (
        <div className="grid grid-cols-1 md:grid-cols-2 lg:grid-cols-3 gap-4">
          {results.map(doc => (
            <DocumentCard key={doc.id} document={doc} onClick={setSelectedDoc} />
          ))}
        </div>
      ) : query.length >= 2 ? (
        <div className="text-center py-20 bg-card rounded-xl border">
          <Search className="h-12 w-12 text-muted-foreground/30 mx-auto mb-3" />
          <p className="text-muted-foreground">Nenhum resultado encontrado</p>
        </div>
      ) : (
        <div className="text-center py-20 bg-card rounded-xl border">
          <FileText className="h-12 w-12 text-muted-foreground/20 mx-auto mb-3" />
          <p className="text-muted-foreground">Digite pelo menos 2 caracteres para buscar</p>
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
