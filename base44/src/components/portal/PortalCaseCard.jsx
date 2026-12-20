import React from 'react';
import { Badge } from '@/components/ui/badge';
import { Scale, History, Landmark } from 'lucide-react';
import { CASE_STATUS } from '@/lib/legalLabels';
import { cn } from '@/lib/utils';

const formatDate = (value) => {
  if (!value) return '—';
  const date = new Date(value);
  return Number.isNaN(date.getTime()) ? '—' : date.toLocaleDateString('pt-BR');
};

export default function PortalCaseCard({ legalCase, movements = [] }) {
  const status = CASE_STATUS[legalCase.status] || CASE_STATUS.ativo;

  return (
    <div className="rounded-xl border bg-card p-4 space-y-3">
      <div className="flex items-start justify-between gap-3">
        <div className="flex items-start gap-3 min-w-0">
          <div className="h-10 w-10 rounded-lg bg-primary/5 flex items-center justify-center flex-shrink-0">
            <Scale className="h-5 w-5 text-primary/70" />
          </div>
          <div className="min-w-0">
            <p className="font-medium text-sm leading-snug">{legalCase.title}</p>
            <p className="text-[11px] text-muted-foreground mt-0.5">
              {[legalCase.practice_area, legalCase.court_or_organ].filter(Boolean).join(' · ') || 'Processo'}
            </p>
          </div>
        </div>
        <Badge variant="outline" className={cn('text-[10px] border flex-shrink-0', status.className)}>{status.label}</Badge>
      </div>

      {legalCase.client_friendly_summary && (
        <p className="text-sm text-foreground/85 leading-relaxed whitespace-pre-wrap">
          {legalCase.client_friendly_summary}
        </p>
      )}

      {legalCase.cnj_number && (
        <p className="text-[11px] text-muted-foreground flex items-center gap-1.5 font-mono">
          <Landmark className="h-3 w-3" /> {legalCase.cnj_number}
        </p>
      )}

      <div className="pt-2 border-t">
        <p className="text-[10px] uppercase tracking-wider text-muted-foreground mb-2 flex items-center gap-1.5">
          <History className="h-3 w-3" /> Linha do tempo
        </p>
        {movements.length === 0 ? (
          <p className="text-xs text-muted-foreground">Nenhuma movimentação liberada até o momento.</p>
        ) : (
          <ol className="relative border-l border-border ml-1.5 space-y-3">
            {movements.map(movement => (
              <li key={movement.id} className="ml-4">
                <span className="absolute -left-[5px] mt-1.5 h-2.5 w-2.5 rounded-full bg-primary/40 border border-background" />
                <p className="text-[11px] text-muted-foreground">{formatDate(movement.movement_date)}</p>
                <p className="text-sm text-foreground/90">
                  {movement.client_friendly_text || movement.movement_name}
                </p>
              </li>
            ))}
          </ol>
        )}
      </div>
    </div>
  );
}
