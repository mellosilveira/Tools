import React, { useMemo, useState } from 'react';
import { apiClient } from '@/api/entityClient';
import { useQuery, useQueryClient } from '@tanstack/react-query';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from '@/components/ui/select';
import { Dialog, DialogContent, DialogHeader, DialogTitle } from '@/components/ui/dialog';
import { Skeleton } from '@/components/ui/skeleton';
import { Tabs, TabsList, TabsTrigger } from '@/components/ui/tabs';
import BackHeader from '@/components/layout/BackHeader';
import LeadForm from '@/components/crm/LeadForm';
import LeadKanban from '@/components/crm/LeadKanban';
import LeadList from '@/components/crm/LeadList';
import ConvertLeadDialog from '@/components/crm/ConvertLeadDialog';
import { useAccessControl } from '@/hooks/useAccessControl';
import { LEAD_ORIGINS } from '@/lib/crm';
import { PRACTICE_AREAS } from '@/lib/legalLabels';
import { buildWhatsAppLink } from '@/lib/whatsapp';
import { Plus, KanbanSquare, List, Users, Search } from 'lucide-react';
import { toast } from 'sonner';

const ALLOWED_ROLES = ['admin', 'admin_profissional', 'gerente', 'profissional'];

export default function Atendimento() {
  const queryClient = useQueryClient();
  const { role, isAdmin, currentUser, isLoading: loadingUser } = useAccessControl();
  const [view, setView] = useState('kanban');
  const [filters, setFilters] = useState({ area: 'todas', responsible: 'todos', origin: 'todas', search: '' });
  const [formOpen, setFormOpen] = useState(false);
  const [editing, setEditing] = useState(null);
  const [converting, setConverting] = useState(null);
  const [saving, setSaving] = useState(false);

  const { data: leads = [], isLoading } = useQuery({
    queryKey: ['leads'],
    queryFn: () => apiClient.entities.LegalLead.list('-created_date', 300),
  });

  const { data: users = [] } = useQuery({
    queryKey: ['users'],
    queryFn: () => apiClient.entities.User.list(),
    enabled: isAdmin,
  });

  const filtered = useMemo(() => leads.filter(lead => {
    if (filters.area !== 'todas' && lead.practice_area !== filters.area) return false;
    if (filters.responsible !== 'todos' && lead.responsible_user_id !== filters.responsible) return false;
    if (filters.origin !== 'todas' && lead.origin !== filters.origin) return false;
    if (filters.search) {
      const term = filters.search.toLowerCase();
      const haystack = [lead.name, lead.document_number, lead.phone, lead.email].join(' ').toLowerCase();
      if (!haystack.includes(term)) return false;
    }
    return true;
  }), [leads, filters]);

  const inTriagem = leads.filter(lead => ['novo_contato', 'em_triagem'].includes(lead.stage)).length;
  const propostas = leads.filter(lead => lead.stage === 'proposta_enviada').length;

  const invalidate = () => {
    queryClient.invalidateQueries({ queryKey: ['leads'] });
    queryClient.invalidateQueries({ queryKey: ['dashboard-leads'] });
  };

  const handleSave = async (data) => {
    setSaving(true);
    try {
      const payload = {
        ...data,
        company_id: currentUser?.company_id || '',
        created_at: editing?.created_at || new Date().toISOString(),
      };
      if (editing) {
        await apiClient.entities.LegalLead.update(editing.id, payload);
        toast.success('Lead atualizado');
      } else {
        await apiClient.entities.LegalLead.create(payload);
        toast.success('Lead cadastrado');
      }
      invalidate();
      setFormOpen(false);
      setEditing(null);
    } catch (error) {
      toast.error(error?.response?.data?.error || 'Não foi possível salvar o lead');
    } finally {
      setSaving(false);
    }
  };

  const handleStageChange = async (lead, stage) => {
    try {
      await apiClient.entities.LegalLead.update(lead.id, { stage });
      invalidate();
    } catch {
      toast.error('Não foi possível mover este lead');
    }
  };

  const handleWhatsApp = (lead) => {
    const message = `Olá, ${String(lead.name || '').trim().split(/\s+/)[0] || 'tudo bem'}! Aqui é do escritório de advocacia. Recebemos seu contato sobre ${lead.practice_area || 'seu caso'} e podemos conversar por aqui.`;
    const link = buildWhatsAppLink(lead.phone, message);
    if (!link) {
      toast.error('Este lead não possui telefone/WhatsApp cadastrado');
      return;
    }
    window.open(link, '_blank', 'noopener,noreferrer');
  };

  if (loadingUser) {
    return (
      <div className="space-y-4">
        <Skeleton className="h-10 w-56" />
        <Skeleton className="h-40 rounded-xl" />
      </div>
    );
  }

  if (!ALLOWED_ROLES.includes(role)) {
    return (
      <div className="text-center py-24">
        <Users className="h-10 w-10 text-muted-foreground/25 mx-auto mb-2" />
        <p className="font-heading text-lg font-semibold">Área restrita</p>
        <p className="text-sm text-muted-foreground mt-1">O CRM de atendimento está disponível para advogados e gestão.</p>
      </div>
    );
  }

  return (
    <div className="space-y-6">
      <BackHeader title="Atendimento (CRM)" backPath="/" />

      <div className="flex flex-col sm:flex-row sm:items-end justify-between gap-3">
        <div>
          <h1 className="font-heading text-2xl font-bold">Triagem de novos atendimentos</h1>
          <p className="text-sm text-muted-foreground mt-1">
            {inTriagem} em triagem · {propostas} proposta(s) enviada(s) · {leads.length} leads no funil
          </p>
        </div>
        <div className="flex items-center gap-2">
          <Tabs value={view} onValueChange={setView}>
            <TabsList>
              <TabsTrigger value="kanban"><KanbanSquare className="h-3.5 w-3.5 mr-1.5" /> Kanban</TabsTrigger>
              <TabsTrigger value="lista"><List className="h-3.5 w-3.5 mr-1.5" /> Lista</TabsTrigger>
            </TabsList>
          </Tabs>
          <Button size="sm" onClick={() => { setEditing(null); setFormOpen(true); }}>
            <Plus className="h-3.5 w-3.5 mr-1.5" /> Novo lead
          </Button>
        </div>
      </div>

      <div className="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-4 gap-2">
        <div className="relative">
          <Search className="h-3.5 w-3.5 absolute left-2.5 top-1/2 -translate-y-1/2 text-muted-foreground" />
          <Input
            className="pl-8 h-9"
            placeholder="Buscar por nome, documento ou telefone"
            value={filters.search}
            onChange={event => setFilters(prev => ({ ...prev, search: event.target.value }))}
          />
        </div>
        <Select value={filters.area} onValueChange={value => setFilters(prev => ({ ...prev, area: value }))}>
          <SelectTrigger className="h-9"><SelectValue placeholder="Área" /></SelectTrigger>
          <SelectContent>
            <SelectItem value="todas">Todas as áreas</SelectItem>
            {PRACTICE_AREAS.map(area => <SelectItem key={area} value={area}>{area}</SelectItem>)}
          </SelectContent>
        </Select>
        <Select value={filters.origin} onValueChange={value => setFilters(prev => ({ ...prev, origin: value }))}>
          <SelectTrigger className="h-9"><SelectValue placeholder="Origem" /></SelectTrigger>
          <SelectContent>
            <SelectItem value="todas">Todas as origens</SelectItem>
            {Object.entries(LEAD_ORIGINS).map(([value, label]) => <SelectItem key={value} value={value}>{label}</SelectItem>)}
          </SelectContent>
        </Select>
        {isAdmin && (
          <Select value={filters.responsible} onValueChange={value => setFilters(prev => ({ ...prev, responsible: value }))}>
            <SelectTrigger className="h-9"><SelectValue placeholder="Responsável" /></SelectTrigger>
            <SelectContent>
              <SelectItem value="todos">Todos os responsáveis</SelectItem>
              {users.map(user => (
                <SelectItem key={user.id} value={user.id}>{user.full_name || user.email}</SelectItem>
              ))}
            </SelectContent>
          </Select>
        )}
      </div>

      {isLoading ? (
        <div className="space-y-3">
          {Array(3).fill(0).map((_, index) => <Skeleton key={index} className="h-28 rounded-xl" />)}
        </div>
      ) : filtered.length === 0 ? (
        <div className="py-16 text-center bg-card rounded-xl border">
          <Users className="h-10 w-10 text-muted-foreground/25 mx-auto mb-2" />
          <p className="text-sm text-muted-foreground">Nenhum lead neste filtro</p>
          <Button size="sm" variant="outline" className="mt-3" onClick={() => { setEditing(null); setFormOpen(true); }}>
            <Plus className="h-3.5 w-3.5 mr-1.5" /> Cadastrar primeiro lead
          </Button>
        </div>
      ) : view === 'kanban' ? (
        <LeadKanban
          leads={filtered}
          onEdit={(lead) => { setEditing(lead); setFormOpen(true); }}
          onConvert={setConverting}
          onWhatsApp={handleWhatsApp}
          onStageChange={handleStageChange}
        />
      ) : (
        <LeadList
          leads={filtered}
          onEdit={(lead) => { setEditing(lead); setFormOpen(true); }}
          onConvert={setConverting}
          onWhatsApp={handleWhatsApp}
          onStageChange={handleStageChange}
        />
      )}

      <Dialog open={formOpen} onOpenChange={(value) => { setFormOpen(value); if (!value) setEditing(null); }}>
        <DialogContent className="max-w-2xl max-h-[92vh] overflow-y-auto">
          <DialogHeader>
            <DialogTitle className="font-heading">{editing ? 'Editar lead' : 'Novo atendimento'}</DialogTitle>
          </DialogHeader>
          <LeadForm
            lead={editing}
            onSubmit={handleSave}
            onCancel={() => { setFormOpen(false); setEditing(null); }}
            isSubmitting={saving}
          />
        </DialogContent>
      </Dialog>

      <ConvertLeadDialog
        open={!!converting}
        lead={converting}
        onClose={() => setConverting(null)}
      />
    </div>
  );
}
