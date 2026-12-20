import React from 'react';
import { apiClient } from '@/api/entityClient';
import { useQuery } from '@tanstack/react-query';
import { useNavigate } from 'react-router-dom';
import { Inbox } from 'lucide-react';
import { Card, CardContent } from '@/components/ui/card';

export default function DjenPendingCard() {
  const navigate = useNavigate();

  const { data: pending = 0 } = useQuery({
    queryKey: ['official-publications-pending'],
    queryFn: () => apiClient.entities.OfficialPublication.count({ triage_status: 'nova' }),
  });

  return (
    <Card
      className="cursor-pointer hover:border-primary/40 transition-colors"
      onClick={() => navigate('/publicacoes')}
    >
      <CardContent className="p-4 flex items-center gap-3">
        <div className="h-10 w-10 rounded-lg bg-primary/5 flex items-center justify-center flex-shrink-0">
          <Inbox className="h-5 w-5 text-primary/70" />
        </div>
        <div className="min-w-0 flex-1">
          <p className="text-sm font-medium">Publicações DJEN pendentes de triagem</p>
          <p className="text-xs text-muted-foreground">
            {pending > 0 ? `${pending} comunicação(ões) aguardando leitura` : 'Nenhuma publicação pendente'}
          </p>
        </div>
        <span className="font-heading text-2xl font-bold text-foreground">{pending}</span>
      </CardContent>
    </Card>
  );
}
