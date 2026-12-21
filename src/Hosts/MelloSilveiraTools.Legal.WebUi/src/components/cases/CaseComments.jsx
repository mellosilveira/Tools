import React, { useState } from 'react';
import { apiClient } from '@/api/entityClient';
import { useQuery, useMutation, useQueryClient } from '@tanstack/react-query';
import { Button } from '@/components/ui/button';
import { Textarea } from '@/components/ui/textarea';
import { Loader2, Send, MessageSquare, Trash2 } from 'lucide-react';
import { format } from 'date-fns';
import { ptBR } from 'date-fns/locale';
import { useAccessControl } from '@/hooks/useAccessControl';
import { toast } from 'sonner';

export default function CaseComments({ legalCase }) {
  const [text, setText] = useState('');
  const queryClient = useQueryClient();
  const { currentUser } = useAccessControl();

  const { data: comments = [], isLoading } = useQuery({
    queryKey: ['case-comments', legalCase?.id],
    queryFn: () => apiClient.entities.CaseComment.filter({ case_id: legalCase.id }, '-created_date', 100),
    enabled: !!legalCase?.id,
  });

  const createMutation = useMutation({
    mutationFn: (data) => apiClient.entities.CaseComment.create(data),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['case-comments', legalCase.id] });
      setText('');
      toast.success('Comentário adicionado');
    },
    onError: () => toast.error('Não foi possível salvar o comentário'),
  });

  const deleteMutation = useMutation({
    mutationFn: (id) => apiClient.entities.CaseComment.delete(id),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['case-comments', legalCase.id] });
      toast.success('Comentário removido');
    },
    onError: () => toast.error('Sem permissão para remover este comentário'),
  });

  const handleSubmit = (e) => {
    e.preventDefault();
    if (!text.trim()) return;
    createMutation.mutate({
      case_id: legalCase.id,
      case_title: legalCase.title,
      text: text.trim(),
      user_id: currentUser?.id || '',
      user_name: currentUser?.full_name || currentUser?.email || 'Usuário',
      company_id: currentUser?.company_id || '',
    });
  };

  const canDelete = (comment) =>
    comment.user_id === currentUser?.id || ['admin', 'admin_profissional'].includes(currentUser?.role);

  return (
    <div className="space-y-4">
      <form onSubmit={handleSubmit} className="space-y-2">
        <Textarea
          value={text}
          onChange={e => setText(e.target.value)}
          placeholder="Escreva um comentário interno sobre este caso..."
          className="h-20"
        />
        <div className="flex justify-end">
          <Button type="submit" size="sm" disabled={!text.trim() || createMutation.isPending}>
            {createMutation.isPending ? <Loader2 className="h-3.5 w-3.5 mr-1.5 animate-spin" /> : <Send className="h-3.5 w-3.5 mr-1.5" />}
            Comentar
          </Button>
        </div>
      </form>

      {isLoading ? (
        <div className="py-6 flex justify-center"><Loader2 className="h-4 w-4 animate-spin text-muted-foreground" /></div>
      ) : comments.length === 0 ? (
        <div className="py-10 text-center border rounded-xl">
          <MessageSquare className="h-8 w-8 text-muted-foreground/25 mx-auto mb-2" />
          <p className="text-sm text-muted-foreground">Nenhum comentário neste caso ainda</p>
        </div>
      ) : (
        <div className="space-y-3">
          {comments.map(comment => (
            <div key={comment.id} className="flex items-start gap-3 p-3 rounded-lg bg-muted/40">
              <div className="h-8 w-8 rounded-full bg-primary/10 flex items-center justify-center text-xs font-semibold text-primary flex-shrink-0">
                {(comment.user_name || '?')[0]?.toUpperCase()}
              </div>
              <div className="flex-1 min-w-0">
                <div className="flex items-center gap-2 flex-wrap">
                  <p className="text-sm font-medium">{comment.user_name || 'Usuário'}</p>
                  <p className="text-[11px] text-muted-foreground">
                    {format(new Date(comment.created_date), "dd/MM/yyyy 'às' HH:mm", { locale: ptBR })}
                  </p>
                </div>
                <p className="text-sm text-foreground/90 mt-1 whitespace-pre-wrap break-words">{comment.text}</p>
              </div>
              {canDelete(comment) && (
                <Button
                  variant="ghost"
                  size="icon"
                  className="h-7 w-7 text-muted-foreground hover:text-destructive flex-shrink-0"
                  onClick={() => deleteMutation.mutate(comment.id)}
                >
                  <Trash2 className="h-3.5 w-3.5" />
                </Button>
              )}
            </div>
          ))}
        </div>
      )}
    </div>
  );
}
