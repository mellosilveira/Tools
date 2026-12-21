import React, { useState, useMemo } from 'react';
import { apiClient } from '@/api/entityClient';
import { useQuery } from '@tanstack/react-query';
import { useNavigate } from 'react-router-dom';
import { Input } from '@/components/ui/input';
import { Button } from '@/components/ui/button';
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from '@/components/ui/select';
import { Search, Plus, Grid3X3, List, SlidersHorizontal } from 'lucide-react';
import DocumentCard from '@/components/documents/DocumentCard';
import DocumentDetail from '@/components/documents/DocumentDetail';
import { Skeleton } from '@/components/ui/skeleton';
import { useAccessControl } from '@/hooks/useAccessControl';
import AccessDeniedCard from '@/components/access/AccessDeniedCard';
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table';
import ConfidentialityBadge from '@/components/documents/ConfidentialityBadge';
import StatusBadge from '@/components/documents/StatusBadge';
import CategoryIcon from '@/components/documents/CategoryIcon';
import { format } from 'date-fns';
import { ptBR } from 'date-fns/locale';
import { motion, AnimatePresence } from 'framer-motion';

const categoryLabels = {
  contrato: 'Contrato', procuração: 'Procuração', petição: 'Petição',
  parecer: 'Parecer', notificação: 'Notificação', certidão: 'Certidão',
  escritura: 'Escritura', acordo: 'Acordo', sentença: 'Sentença',
  recurso: 'Recurso', outro: 'Outro',
};

export default function Documents() {
  const navigate = useNavigate();
  const [selectedDoc, setSelectedDoc] = useState(null);
  const [search, setSearch] = useState('');
  const [categoryFilter, setCategoryFilter] = useState('all');
  const [confidentialityFilter, setConfidentialityFilter] = useState('all');
  const [statusFilter, setStatusFilter] = useState('all');
  const [view, setView] = useState('grid');
  const [showFilters, setShowFilters] = useState(false);

  const { filterDocuments, canAccess } = useAccessControl();

  const { data: allDocuments = [], isLoading } = useQuery({
    queryKey: ['documents'],
    queryFn: () => apiClient.entities.Document.list('-created_date', 200),
  });

  const documents = filterDocuments(allDocuments);
  const hiddenCount = {
    confidencial: allDocuments.filter(d => d.confidentiality === 'confidencial' && !canAccess('confidencial')).length,
    restrito: allDocuments.filter(d => d.confidentiality === 'restrito' && !canAccess('restrito')).length,
  };

  const filtered = useMemo(() => {
    return documents.filter(doc => {
      if (doc.status === 'arquivado') return false;
      const searchMatch = !search || 
        doc.title?.toLowerCase().includes(search.toLowerCase()) ||
        doc.client_name?.toLowerCase().includes(search.toLowerCase()) ||
        doc.case_number?.toLowerCase().includes(search.toLowerCase()) ||
        doc.tags?.some(t => t.toLowerCase().includes(search.toLowerCase()));
      const catMatch = categoryFilter === 'all' || doc.category === categoryFilter;
      const confMatch = confidentialityFilter === 'all' || doc.confidentiality === confidentialityFilter;
      const statMatch = statusFilter === 'all' || doc.status === statusFilter;
      return searchMatch && catMatch && confMatch && statMatch;
    });
  }, [documents, search, categoryFilter, confidentialityFilter, statusFilter]);

  return (
    <div className="space-y-6">
      <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-4">
        <div>
          <h1 className="font-heading text-2xl font-bold">Documentos</h1>
          <p className="text-sm text-muted-foreground">{filtered.length} documento{filtered.length !== 1 ? 's' : ''} encontrado{filtered.length !== 1 ? 's' : ''}</p>
        </div>
        <Button onClick={() => navigate('/upload')}>
          <Plus className="h-4 w-4 mr-2" /> Novo Documento
        </Button>
      </div>

      {/* Access denied notices */}
      {(hiddenCount.confidencial > 0 || hiddenCount.restrito > 0) && (
        <div className="space-y-2">
          {hiddenCount.confidencial > 0 && <AccessDeniedCard count={hiddenCount.confidencial} level="confidencial" />}
          {hiddenCount.restrito > 0 && <AccessDeniedCard count={hiddenCount.restrito} level="restrito" />}
        </div>
      )}

      {/* Search & Filters */}
      <div className="space-y-3">
        <div className="flex gap-2">
          <div className="relative flex-1">
            <Search className="absolute left-3 top-1/2 -translate-y-1/2 h-4 w-4 text-muted-foreground" />
            <Input
              placeholder="Buscar por título, cliente, processo ou tag..."
              value={search}
              onChange={e => setSearch(e.target.value)}
              className="pl-9"
            />
          </div>
          <Button variant="outline" size="icon" onClick={() => setShowFilters(!showFilters)}>
            <SlidersHorizontal className="h-4 w-4" />
          </Button>
          <div className="hidden sm:flex border rounded-lg overflow-hidden">
            <Button variant={view === 'grid' ? 'secondary' : 'ghost'} size="icon" className="rounded-none" onClick={() => setView('grid')}>
              <Grid3X3 className="h-4 w-4" />
            </Button>
            <Button variant={view === 'list' ? 'secondary' : 'ghost'} size="icon" className="rounded-none" onClick={() => setView('list')}>
              <List className="h-4 w-4" />
            </Button>
          </div>
        </div>

        <AnimatePresence>
          {showFilters && (
            <motion.div
              initial={{ height: 0, opacity: 0 }}
              animate={{ height: 'auto', opacity: 1 }}
              exit={{ height: 0, opacity: 0 }}
              className="overflow-hidden"
            >
              <div className="flex flex-wrap gap-3 pb-2">
                <Select value={categoryFilter} onValueChange={setCategoryFilter}>
                  <SelectTrigger className="w-40"><SelectValue placeholder="Categoria" /></SelectTrigger>
                  <SelectContent>
                    <SelectItem value="all">Todas Categorias</SelectItem>
                    {Object.entries(categoryLabels).map(([v, l]) => <SelectItem key={v} value={v}>{l}</SelectItem>)}
                  </SelectContent>
                </Select>
                <Select value={confidentialityFilter} onValueChange={setConfidentialityFilter}>
                  <SelectTrigger className="w-40"><SelectValue placeholder="Confidencialidade" /></SelectTrigger>
                  <SelectContent>
                    <SelectItem value="all">Todos Níveis</SelectItem>
                    <SelectItem value="público">Público</SelectItem>
                    <SelectItem value="interno">Interno</SelectItem>
                    <SelectItem value="confidencial">Confidencial</SelectItem>
                    <SelectItem value="restrito">Restrito</SelectItem>
                  </SelectContent>
                </Select>
                <Select value={statusFilter} onValueChange={setStatusFilter}>
                  <SelectTrigger className="w-40"><SelectValue placeholder="Status" /></SelectTrigger>
                  <SelectContent>
                    <SelectItem value="all">Todos Status</SelectItem>
                    <SelectItem value="rascunho">Rascunho</SelectItem>
                    <SelectItem value="em_revisão">Em Revisão</SelectItem>
                    <SelectItem value="aprovado">Aprovado</SelectItem>
                    <SelectItem value="expirado">Expirado</SelectItem>
                  </SelectContent>
                </Select>
                {(categoryFilter !== 'all' || confidentialityFilter !== 'all' || statusFilter !== 'all') && (
                  <Button variant="ghost" size="sm" onClick={() => { setCategoryFilter('all'); setConfidentialityFilter('all'); setStatusFilter('all'); }}>
                    Limpar filtros
                  </Button>
                )}
              </div>
            </motion.div>
          )}
        </AnimatePresence>
      </div>

      {/* Loading */}
      {isLoading && (
        <div className="grid grid-cols-1 md:grid-cols-2 lg:grid-cols-3 gap-4">
          {Array(6).fill(0).map((_, i) => <Skeleton key={i} className="h-48 rounded-xl" />)}
        </div>
      )}

      {/* Grid View */}
      {!isLoading && view === 'grid' && (
        filtered.length > 0 ? (
          <div className="grid grid-cols-1 md:grid-cols-2 lg:grid-cols-3 gap-4">
            {filtered.map(doc => (
              <DocumentCard key={doc.id} document={doc} onClick={setSelectedDoc} />
            ))}
          </div>
        ) : (
          <div className="text-center py-20 bg-card rounded-xl border">
            <Search className="h-12 w-12 text-muted-foreground/30 mx-auto mb-3" />
            <p className="text-muted-foreground">Nenhum documento encontrado</p>
          </div>
        )
      )}

      {/* List View */}
      {!isLoading && view === 'list' && filtered.length > 0 && (
        <div className="bg-card rounded-xl border overflow-hidden">
          <Table>
            <TableHeader>
              <TableRow>
                <TableHead>Documento</TableHead>
                <TableHead>Categoria</TableHead>
                <TableHead>Confidencialidade</TableHead>
                <TableHead>Status</TableHead>
                <TableHead>Cliente</TableHead>
                <TableHead>Data</TableHead>
              </TableRow>
            </TableHeader>
            <TableBody>
              {filtered.map(doc => (
                <TableRow key={doc.id} className="cursor-pointer hover:bg-muted/50" onClick={() => setSelectedDoc(doc)}>
                  <TableCell className="font-medium">{doc.title}</TableCell>
                  <TableCell>
                    <div className="flex items-center gap-1.5">
                      <CategoryIcon category={doc.category} className="h-3.5 w-3.5 text-muted-foreground" />
                      <span className="text-sm">{categoryLabels[doc.category]}</span>
                    </div>
                  </TableCell>
                  <TableCell><ConfidentialityBadge level={doc.confidentiality} /></TableCell>
                  <TableCell><StatusBadge status={doc.status} /></TableCell>
                  <TableCell className="text-muted-foreground">{doc.client_name || '—'}</TableCell>
                  <TableCell className="text-muted-foreground text-sm">
                    {format(new Date(doc.created_date), "dd/MM/yy")}
                  </TableCell>
                </TableRow>
              ))}
            </TableBody>
          </Table>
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
