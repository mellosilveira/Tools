import React from 'react';
import { Badge } from '@/components/ui/badge';
import { cn } from '@/lib/utils';

const config = {
  rascunho: 'bg-slate-500/10 text-slate-600 border-slate-500/20',
  em_revisão: 'bg-purple-500/10 text-purple-600 border-purple-500/20',
  aprovado: 'bg-emerald-500/10 text-emerald-600 border-emerald-500/20',
  arquivado: 'bg-zinc-500/10 text-zinc-500 border-zinc-500/20',
  expirado: 'bg-red-500/10 text-red-500 border-red-500/20',
};

const labels = {
  rascunho: 'Rascunho',
  em_revisão: 'Em Revisão',
  aprovado: 'Aprovado',
  arquivado: 'Arquivado',
  expirado: 'Expirado',
};

export default function StatusBadge({ status }) {
  return (
    <Badge variant="outline" className={cn('font-medium text-xs border', config[status] || config.rascunho)}>
      {labels[status] || status}
    </Badge>
  );
}
