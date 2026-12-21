import React from 'react';
import { apiClient } from '@/api/entityClient';
import { useQuery } from '@tanstack/react-query';
import { useNavigate } from 'react-router-dom';
import { Card, CardContent } from '@/components/ui/card';
import { Skeleton } from '@/components/ui/skeleton';
import { FileUp, ArrowRight } from 'lucide-react';

export default function PendingClientUploadsCard() {
  const navigate = useNavigate();
  const { data: requests = [], isLoading } = useQuery({
    queryKey: ['dashboard-client-uploads'],
    queryFn: () => apiClient.entities.DocumentRequest.filter({ status: 'enviado_cliente' }, '-created_date', 50),
  });

  if (isLoading) return <Skeleton className="h-[92px] rounded-xl" />;

  return (
    <Card
      className="cursor-pointer hover:shadow-lg hover:shadow-primary/5 transition-all duration-300"
      onClick={() => navigate('/cases')}
    >
      <CardContent className="p-5">
        <div className="flex items-start justify-between">
          <div className="min-w-0">
            <p className="text-xs font-medium uppercase tracking-wider text-muted-foreground">Documentos de clientes p/ revisão</p>
            <p className="text-3xl font-heading font-bold mt-1">{requests.length}</p>
            <p className="text-xs text-muted-foreground mt-1 truncate">
              {requests.length === 0
                ? 'Nada aguardando revisão'
                : requests.slice(0, 2).map(item => item.title).join(' · ')}
            </p>
          </div>
          <div className="h-11 w-11 rounded-xl bg-primary/5 flex items-center justify-center flex-shrink-0">
            <FileUp className="h-5 w-5 text-primary/60" />
          </div>
        </div>
        <p className="text-[11px] text-primary mt-2 flex items-center gap-1 font-medium">
          Revisar nos processos <ArrowRight className="h-3 w-3" />
        </p>
      </CardContent>
    </Card>
  );
}
