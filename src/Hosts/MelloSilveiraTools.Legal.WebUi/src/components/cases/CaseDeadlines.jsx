import React, { useState } from 'react';
import { apiClient } from '@/api/entityClient';
import { useQuery, useMutation, useQueryClient } from '@tanstack/react-query';
import { Button } from '@/components/ui/button';
import { Dialog, DialogContent, DialogHeader, DialogTitle } from '@/components/ui/dialog';
import { Skeleton } from '@/components/ui/skeleton';
import DeadlineCard from '@/components/deadlines/DeadlineCard';
import DeadlineForm from '@/components/deadlines/DeadlineForm';
import DeadlineCompleteDialog from '@/components/deadlines/DeadlineCompleteDialog';
import { CalendarClock, Plus } from 'lucide-react';
import { toast } from 'sonner';

export default function CaseDeadlines({ legalCase }) {
  const queryClient = useQueryClient();
  const [formOpen, setFormOpen] = useState(false);
  const [editing, setEditing] = useState(null);
  const [completing, setCompleting] = useState(null);

  const { data: deadlines = [], isLoading } = useQuery({
    queryKey: ['deadlines', 'case', legalCase.id],
    queryFn: () => apiClient.entities.LegalDeadline.filter({ case_id: legalCase.id }, 'fatal_due_date', 100),
  });

  const invalidate = () => queryClient.invalidateQueries({ queryKey: ['deadlines'] });

  const createMutation = useMutation({
    mutationFn: (data) => apiClient.entities.LegalDeadline.create(data),
    onSuccess: () => { invalidate(); toast.success('Prazo criado'); setFormOpen(false); },
    onError: () => toast.error('Não foi possível criar o prazo'),
  });

  const updateMutation = useMutation({
    mutationFn: ({ id, data }) => apiClient.entities.LegalDeadline.update(id, data),
    onSuccess: () => { invalidate(); toast.success('Prazo atualizado'); setEditing(null); },
    onError: () => toast.error('Não foi possível atualizar o prazo'),
  });

  const defaults = {
    caseId: legalCase.id,
    caseTitle: legalCase.title,
    clientId: legalCase.client_id,
    clientName: legalCase.client_name,
  };

  return (
    <div className="space-y-4">
      <div className="flex items-center justify-between">
        <p className="text-xs text-muted-foreground">
          {deadlines.length} prazo{deadlines.length !== 1 ? 's' : ''} · audiências, diligências e prazos fatais deste caso
        </p>
        <Button size="sm" onClick={() => setFormOpen(true)}>
          <Plus className="h-3.5 w-3.5 mr-1.5" /> Novo Prazo
        </Button>
      </div>

      {isLoading ? (
        <div className="space-y-3">
          {[...Array(2)].map((_, i) => <Skeleton key={i} className="h-24 rounded-xl" />)}
        </div>
      ) : deadlines.length === 0 ? (
        <div className="py-14 text-center bg-card rounded-xl border">
          <CalendarClock className="h-10 w-10 text-muted-foreground/25 mx-auto mb-2" />
          <p className="text-sm font-medium text-muted-foreground">Nenhum prazo cadastrado</p>
          <p className="text-xs text-muted-foreground/70 mt-1">
            Cadastre prazos fatais, audiências e diligências para receber os alertas da controladoria.
          </p>
        </div>
      ) : (
        <div className="space-y-3">
          {deadlines.map(deadline => (
            <DeadlineCard
              key={deadline.id}
              deadline={deadline}
              onClick={setEditing}
              onComplete={setCompleting}
            />
          ))}
        </div>
      )}

      <Dialog open={formOpen} onOpenChange={setFormOpen}>
        <DialogContent className="max-w-3xl max-h-[90vh] overflow-y-auto">
          <DialogHeader><DialogTitle className="font-heading">Novo Prazo do Caso</DialogTitle></DialogHeader>
          <DeadlineForm
            defaults={defaults}
            onSubmit={(data) => createMutation.mutate(data)}
            onCancel={() => setFormOpen(false)}
            isSubmitting={createMutation.isPending}
          />
        </DialogContent>
      </Dialog>

      <Dialog open={!!editing} onOpenChange={(open) => { if (!open) setEditing(null); }}>
        <DialogContent className="max-w-3xl max-h-[90vh] overflow-y-auto">
          <DialogHeader><DialogTitle className="font-heading">Editar Prazo</DialogTitle></DialogHeader>
          {editing && (
            <DeadlineForm
              key={editing.id}
              deadline={editing}
              defaults={defaults}
              onSubmit={(data) => updateMutation.mutate({ id: editing.id, data })}
              onCancel={() => setEditing(null)}
              isSubmitting={updateMutation.isPending}
            />
          )}
        </DialogContent>
      </Dialog>

      <DeadlineCompleteDialog
        deadline={completing}
        open={!!completing}
        onClose={() => setCompleting(null)}
      />
    </div>
  );
}
