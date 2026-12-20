import React from 'react';
import { apiClient } from '@/api/entityClient';
import { useQuery } from '@tanstack/react-query';
import { useNavigate } from 'react-router-dom';
import { Card, CardContent } from '@/components/ui/card';
import { FileSignature, ArrowRight } from 'lucide-react';

export default function ContractAlertsCard() {
  const navigate = useNavigate();

  const { data } = useQuery({
    queryKey: ['contract-alerts'],
    queryFn: async () => {
      const today = new Date().toISOString().slice(0, 10);
      const limit = new Date(Date.now() + 30 * 86400000).toISOString().slice(0, 10);
      const [awaiting, expiring] = await Promise.all([
        apiClient.entities.ContractDocument.count({ lifecycle_status: 'aguardando_assinatura' }),
        apiClient.entities.ContractDocument.count({ expiration_date: { $gte: today, $lte: limit } }),
      ]);
      return { awaiting, expiring };
    },
  });

  const awaiting = data?.awaiting || 0;
  const expiring = data?.expiring || 0;

  return (
    <Card
      className="cursor-pointer hover:shadow-sm transition-shadow"
      onClick={() => navigate('/minutas?status=aguardando_assinatura')}
    >
      <CardContent className="p-4 flex items-center justify-between gap-3">
        <div className="flex items-center gap-3 min-w-0">
          <div className="h-10 w-10 rounded-xl bg-primary/5 flex items-center justify-center flex-shrink-0">
            <FileSignature className="h-5 w-5 text-primary/70" />
          </div>
          <div className="min-w-0">
            <p className="text-sm font-medium">Minutas & Contratos</p>
            <p className="text-[11px] text-muted-foreground">
              {awaiting} aguardando assinatura · {expiring} vencendo em 30 dias
            </p>
          </div>
        </div>
        <div className="flex items-center gap-2 flex-shrink-0">
          <span className="text-xl font-bold tabular-nums">{awaiting + expiring}</span>
          <ArrowRight className="h-4 w-4 text-muted-foreground" />
        </div>
      </CardContent>
    </Card>
  );
}
