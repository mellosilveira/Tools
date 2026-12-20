import React from 'react';
import { apiClient } from '@/api/entityClient';
import { useQuery } from '@tanstack/react-query';
import { useNavigate } from 'react-router-dom';
import { Card, CardContent } from '@/components/ui/card';
import { Skeleton } from '@/components/ui/skeleton';
import { Users, ArrowRight } from 'lucide-react';

export default function CrmPipelineCard() {
  const navigate = useNavigate();
  const { data: leads = [], isLoading } = useQuery({
    queryKey: ['dashboard-leads'],
    queryFn: () => apiClient.entities.LegalLead.list('-created_date', 300),
  });

  const triagem = leads.filter(lead => ['novo_contato', 'em_triagem'].includes(lead.stage)).length;
  const propostas = leads.filter(lead => lead.stage === 'proposta_enviada').length;

  if (isLoading) return <Skeleton className="h-[92px] rounded-xl" />;

  return (
    <Card
      className="cursor-pointer hover:shadow-lg hover:shadow-primary/5 transition-all duration-300"
      onClick={() => navigate('/atendimento')}
    >
      <CardContent className="p-5">
        <div className="flex items-start justify-between">
          <div>
            <p className="text-xs font-medium uppercase tracking-wider text-muted-foreground">Leads em triagem / proposta</p>
            <p className="text-3xl font-heading font-bold mt-1">
              {triagem + propostas}
            </p>
            <p className="text-xs text-muted-foreground mt-1">
              {triagem} em triagem · {propostas} com proposta
            </p>
          </div>
          <div className="h-11 w-11 rounded-xl bg-primary/5 flex items-center justify-center">
            <Users className="h-5 w-5 text-primary/60" />
          </div>
        </div>
        <p className="text-[11px] text-primary mt-2 flex items-center gap-1 font-medium">
          Abrir CRM <ArrowRight className="h-3 w-3" />
        </p>
      </CardContent>
    </Card>
  );
}
