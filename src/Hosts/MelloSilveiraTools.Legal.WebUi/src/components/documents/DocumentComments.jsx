import React, { useState } from 'react';
import { apiClient } from '@/api/entityClient';
import { useQuery, useMutation, useQueryClient } from '@tanstack/react-query';
import { useAccessControl } from '@/hooks/useAccessControl';
import { Button } from '@/components/ui/button';
import { Textarea } from '@/components/ui/textarea';
import { Skeleton } from '@/components/ui/skeleton';
import { format } from 'date-fns';
import { ptBR } from 'date-fns/locale';
import { MessageSquare, Trash2, Loader2, Send } from 'lucide-react';
import { toast } from 'sonner';

export default function DocumentComments({ document }) {
  const queryClient = useQueryClient();
  const { currentUser } = useAccessControl();
  const [text, setText] = useState('');

  const { data: comments = [], isLoading } = useQuery({
    queryKey: ['document-comments', document?.id],
    queryFn: () => apiClient.entities.DocumentComment.filter({ document_id: document.id }, 'created_date', 200),
    enabled: !!document?.id,
  });

  const createMutation = useMutation({
    mutationFn: (data) => apiClient.entities.DocumentComment.create(data),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['document-comments', document.id] });
      setText('');
      toast.success('Comentário adicionado');
    },
    onError: () => toast.error('Erro ao adicionar comentário'),
  });

  const deleteMutation = useMutation({
    mutationFn: (id) => apiClient.entities.DocumentComment.delete(id),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['document-comments', document.id] });
      toast.success('Comentário removido');
    },
    onError: () => toast.error('Erro ao remover comentário'),
  });

  const handleSubmit = (e) => {
    e.preventDefault();
    if (!text.trim() || !currentUser) return;
    createMutation.mutate({
      document_id: document.id,
      document_title: document.title,
      text: text.trim(),
      user_id: currentUser.id,
      user_name: currentUser.full_name || currentUser.email || 'Usuário',
      company_id: currentUser.company_id || '',
    });
  };

  const canDelete = (c) =>
    c.user_id === currentUser?.id || ['admin', 'admin_profissional'].includes(currentUser?.role);

  return (
    <div className="space-y-3">
      <div className="flex items-center gap-2 text-sm font-medium">
        <MessageSquare className="h-4 w-4 text-muted-foreground" />
        Comentários da Equipe
        {comments.length > 0 && <span className="text-xs text-muted-foreground">({comments.length})</span>}
      </div>

      <form onSubmit={handleSubmit} className="space-y-2">
        <Textarea
          value={text}
          onChange={e => setText(e.target.value)}
          placeholder="Adicione uma observação ou nota para a equipe..."
          className="min-h-[60px] text-sm resize-none"
        />
        <Button type="submit" size="sm" disabled={!text.trim() || createMutation.isPending} className="gap-1.5">
          {createMutation.isPending ? <Loader2 className="h-3.5 w-3.5 animate-spin" /> : <Send className="h-3.5 w-3.5" />}
          Enviar
        </Button>
      </form>

      {isLoading ? (
        <div className="space-y-2">{[...Array(2)].map((_, i) => <Skeleton key={i} className="h-14 rounded-lg" />)}</div>
      ) : comments.length === 0 ? (
        <p className="text-xs text-muted-foreground text-center py-2">Nenhum comentário ainda</p>
      ) : (
        <div className="space-y-2 max-h-48 overflow-y-auto">
          {comments.map(c => (
            <div key={c.id} className="flex gap-2 p-2.5 rounded-lg bg-muted/40">
              <div className="h-7 w-7 rounded-full bg-primary/10 flex items-center justify-center text-xs font-semibold text-primary flex-shrink-0">
                {(c.user_name || '?')[0]?.toUpperCase()}
              </div>
              <div className="flex-1 min-w-0">
                <div className="flex items-center justify-between gap-2">
                  <p className="text-xs font-medium">{c.user_name || 'Usuário'}</p>
                  <span className="text-[10px] text-muted-foreground">
                    {c.created_date ? format(new Date(c.created_date), "dd/MM/yyyy HH:mm", { locale: ptBR }) : ''}
                  </span>
                </div>
                <p className="text-sm text-foreground mt-0.5 break-words whitespace-pre-wrap">{c.text}</p>
              </div>
              {canDelete(c) && (
                <button type="button" onClick={() => deleteMutation.mutate(c.id)} className="flex-shrink-0 p-1 text-muted-foreground hover:text-destructive transition-colors">
                  <Trash2 className="h-3.5 w-3.5" />
                </button>
              )}
            </div>
          ))}
        </div>
      )}
    </div>
  );
}
