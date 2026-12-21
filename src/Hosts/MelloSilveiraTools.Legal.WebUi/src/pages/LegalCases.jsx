import React, { useMemo, useState } from 'react';
import { apiClient } from '@/api/entityClient';
import { useQuery, useMutation, useQueryClient } from '@tanstack/react-query';
import { Input } from '@/components/ui/input';
import { Button } from '@/components/ui/button';
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from '@/components/ui/select';
import { Dialog, DialogContent, DialogHeader, DialogTitle } from '@/components/ui/dialog';
import { Skeleton } from '@/components/ui/skeleton';
import { Search, Plus, Scale, SlidersHorizontal } from 'lucide-react';
import { toast } from 'sonner';
import LegalCaseCard from '@/components/cases/LegalCaseCard';
import LegalCaseForm from '@/components/cases/LegalCaseForm';
import { useAccessControl } from '@/hooks/useAccessControl';
import { CASE_TYPE_LABELS, PRACTICE_AREAS, CASE_STATUS } from '@/lib/legalLabels';

export default function LegalCases() {
  const queryClient = useQueryClient();
  const { currentUser, canCreateDocument, canAccess } = useAccessControl();
  const [search, setSearch] = useState('');
  const [typeFilter, setTypeFilter] = useState('all');
  const [areaFilter, setAreaFilter] = useState('all');
  const [statusFilter, setStatusFilter] = useState('all');
  const [confidentialityFilter, setConfidentialityFilter] = useState('all');
  const [showFilters, setShowFilters] = useState(false);
  const [dialogOpen, setDialogOpen] = useState(false);

  const { data: cases = [], isLoading } = useQuery({
    queryKey: ['cases'],
    queryFn: () => apiClient.entities.LegalCase.list('-created_date', 300),
  });

  const createMutation = useMutation({
    mutationFn: (data) => apiClient.entities.LegalCase.create({
      ...data,
      company_id: currentUser?.company_id || '',
      created_at: new Date().toISOString(),
    }),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['cases'] });
      toast.success('Caso cadastrado');
      setDialogOpen(false);
    },
    onError: () => toast.error('Não foi possível cadastrar o caso'),
  });

  const filtered = useMemo(() => {
    const term = search.trim().toLowerCase();
    const digits = term.replace(/\D/g, '');
    return cases.filter(item => {
      const matchesSearch = !term
        || item.title?.toLowerCase().includes(term)
        || item.client_name?.toLowerCase().includes(term)
        || (digits && item.cnj_number?.replace(/\D/g, '').includes(digits));
      const matchesType = typeFilter === 'all' || item.case_type === typeFilter;
      const matchesArea = areaFilter === 'all' || item.practice_area === areaFilter;
      const matchesStatus = statusFilter === 'all' || item.status === statusFilter;
      const matchesConfidentiality = confidentialityFilter === 'all' || item.confidentiality_level === confidentialityFilter;
      return matchesSearch && matchesType && matchesArea && matchesStatus && matchesConfidentiality
        && canAccess(item.confidentiality_level);
    });
  }, [cases, search, typeFilter, areaFilter, statusFilter, confidentialityFilter, canAccess]);

  const hasFilters = typeFilter !== 'all' || areaFilter !== 'all' || statusFilter !== 'all' || confidentialityFilter !== 'all';

  return (
    <div className="space-y-6">
      <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-4">
        <div>
          <h1 className="font-heading text-2xl font-bold">Processos e Casos</h1>
          <p className="text-sm text-muted-foreground">
            {filtered.length} caso{filtered.length !== 1 ? 's' : ''} encontrado{filtered.length !== 1 ? 's' : ''}
          </p>
        </div>
        {canCreateDocument && (
          <Button onClick={() => setDialogOpen(true)}>
            <Plus className="h-4 w-4 mr-2" /> Novo Caso
          </Button>
        )}
      </div>

      <div className="space-y-3">
        <div className="flex gap-2">
          <div className="relative flex-1">
            <Search className="absolute left-3 top-1/2 -translate-y-1/2 h-4 w-4 text-muted-foreground" />
            <Input
              placeholder="Buscar por título, nº CNJ ou cliente..."
              value={search}
              onChange={e => setSearch(e.target.value)}
              className="pl-9"
            />
          </div>
          <Button variant="outline" size="icon" onClick={() => setShowFilters(!showFilters)}>
            <SlidersHorizontal className="h-4 w-4" />
          </Button>
        </div>

        {showFilters && (
          <div className="flex flex-wrap gap-3 pb-1">
            <Select value={typeFilter} onValueChange={setTypeFilter}>
              <SelectTrigger className="w-40"><SelectValue placeholder="Natureza" /></SelectTrigger>
              <SelectContent>
                <SelectItem value="all">Todas as naturezas</SelectItem>
                {Object.entries(CASE_TYPE_LABELS).map(([v, l]) => <SelectItem key={v} value={v}>{l}</SelectItem>)}
              </SelectContent>
            </Select>
            <Select value={areaFilter} onValueChange={setAreaFilter}>
              <SelectTrigger className="w-40"><SelectValue placeholder="Área" /></SelectTrigger>
              <SelectContent>
                <SelectItem value="all">Todas as áreas</SelectItem>
                {PRACTICE_AREAS.map(area => <SelectItem key={area} value={area}>{area}</SelectItem>)}
              </SelectContent>
            </Select>
            <Select value={statusFilter} onValueChange={setStatusFilter}>
              <SelectTrigger className="w-40"><SelectValue placeholder="Situação" /></SelectTrigger>
              <SelectContent>
                <SelectItem value="all">Todas as situações</SelectItem>
                {Object.entries(CASE_STATUS).map(([v, s]) => <SelectItem key={v} value={v}>{s.label}</SelectItem>)}
              </SelectContent>
            </Select>
            <Select value={confidentialityFilter} onValueChange={setConfidentialityFilter}>
              <SelectTrigger className="w-40"><SelectValue placeholder="Confidencialidade" /></SelectTrigger>
              <SelectContent>
                <SelectItem value="all">Todos os níveis</SelectItem>
                <SelectItem value="público">Público</SelectItem>
                <SelectItem value="interno">Interno</SelectItem>
                <SelectItem value="confidencial">Confidencial</SelectItem>
                <SelectItem value="restrito">Restrito</SelectItem>
              </SelectContent>
            </Select>
            {hasFilters && (
              <Button
                variant="ghost"
                size="sm"
                onClick={() => { setTypeFilter('all'); setAreaFilter('all'); setStatusFilter('all'); setConfidentialityFilter('all'); }}
              >
                Limpar filtros
              </Button>
            )}
          </div>
        )}
      </div>

      {isLoading ? (
        <div className="grid grid-cols-1 md:grid-cols-2 lg:grid-cols-3 gap-4">
          {Array(6).fill(0).map((_, i) => <Skeleton key={i} className="h-44 rounded-xl" />)}
        </div>
      ) : filtered.length === 0 ? (
        <div className="text-center py-20 bg-card rounded-xl border">
          <Scale className="h-12 w-12 text-muted-foreground/25 mx-auto mb-3" />
          <p className="text-muted-foreground">Nenhum processo ou caso encontrado</p>
          {canCreateDocument && (
            <button onClick={() => setDialogOpen(true)} className="text-sm text-primary hover:underline font-medium mt-2">
              Cadastrar primeiro caso →
            </button>
          )}
        </div>
      ) : (
        <div className="grid grid-cols-1 md:grid-cols-2 lg:grid-cols-3 gap-4">
          {filtered.map(item => <LegalCaseCard key={item.id} legalCase={item} />)}
        </div>
      )}

      <Dialog open={dialogOpen} onOpenChange={setDialogOpen}>
        <DialogContent className="max-w-2xl max-h-[90vh] overflow-y-auto">
          <DialogHeader><DialogTitle className="font-heading">Novo Processo / Caso</DialogTitle></DialogHeader>
          <LegalCaseForm
            onSubmit={(data) => createMutation.mutate(data)}
            onCancel={() => setDialogOpen(false)}
            isSubmitting={createMutation.isPending}
          />
        </DialogContent>
      </Dialog>
    </div>
  );
}
