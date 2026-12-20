import React from 'react';
import { Link } from 'react-router-dom';
import { Card, CardContent } from '@/components/ui/card';
import { Badge } from '@/components/ui/badge';
import { ChevronRight, Scale, Landmark, Users } from 'lucide-react';
import { CASE_TYPE_LABELS, CASE_STATUS, CONFIDENTIALITY_LABELS, formatCurrency } from '@/lib/legalLabels';
import { cn } from '@/lib/utils';

export default function LegalCaseCard({ legalCase }) {
  const status = CASE_STATUS[legalCase.status] || CASE_STATUS.ativo;

  return (
    <Link to={`/cases/${legalCase.id}`} className="block group">
      <Card className="h-full transition-all duration-300 group-hover:shadow-lg group-hover:shadow-primary/5 group-hover:border-primary/20">
        <CardContent className="p-5 space-y-3">
          <div className="flex items-start justify-between gap-3">
            <div className="flex items-start gap-3 min-w-0">
              <div className="h-10 w-10 rounded-lg bg-primary/5 flex items-center justify-center flex-shrink-0">
                <Scale className="h-5 w-5 text-primary/70" />
              </div>
              <div className="min-w-0">
                <p className="text-[11px] uppercase tracking-wider text-muted-foreground font-medium">
                  {CASE_TYPE_LABELS[legalCase.case_type] || 'Caso'} · {legalCase.practice_area || '—'}
                </p>
                <h3 className="font-heading font-semibold text-sm text-foreground truncate">{legalCase.title}</h3>
                {legalCase.cnj_number && (
                  <p className="text-[11px] text-muted-foreground font-mono">{legalCase.cnj_number}</p>
                )}
              </div>
            </div>
            <ChevronRight className="h-4 w-4 text-muted-foreground/40 group-hover:text-primary transition-colors flex-shrink-0" />
          </div>

          <div className="flex items-center gap-2 flex-wrap">
            <Badge variant="outline" className={cn('text-[10px] border', status.className)}>{status.label}</Badge>
            <Badge variant="outline" className="text-[10px]">{CONFIDENTIALITY_LABELS[legalCase.confidentiality_level] || '—'}</Badge>
          </div>

          <div className="space-y-1 text-xs text-muted-foreground">
            {legalCase.client_name && <p className="flex items-center gap-1.5 truncate"><Users className="h-3 w-3 flex-shrink-0" /> {legalCase.client_name}</p>}
            {legalCase.court_or_organ && <p className="flex items-center gap-1.5 truncate"><Landmark className="h-3 w-3 flex-shrink-0" /> {legalCase.court_or_organ}</p>}
            {legalCase.case_value > 0 && <p className="font-medium text-foreground/80">{formatCurrency(legalCase.case_value)}</p>}
          </div>
        </CardContent>
      </Card>
    </Link>
  );
}
