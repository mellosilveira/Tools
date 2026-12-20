import React, { useState } from 'react';
import { Badge } from '@/components/ui/badge';
import { Button } from '@/components/ui/button';
import {
  Building2, CalendarClock, ChevronDown, ChevronUp, ExternalLink, FilePlus2, Gavel, Link2, XCircle, CheckCheck, Sparkles,
} from 'lucide-react';
import AiActionDialog from '@/components/ai/AiActionDialog';
import { cn } from '@/lib/utils';
import { TRIAGE_STATUS, formatPublicationDate, publicationExcerpt } from '@/lib/publicacoes';

export default function PublicationCard({
  publication,
  expanded,
  caseTitle,
  onToggle,
  onMarkRead,
  onDiscard,
  onCreateDeadline,
  onCreateCase,
  onOpenCase,
  onAiSuggestion,
  canAct = true,
}) {
  const triage = TRIAGE_STATUS[publication.triage_status] || TRIAGE_STATUS.nova;
  const hasCase = !!publication.case_id;
  const [aiOpen, setAiOpen] = useState(false);

  return (
    <>
    <article className="rounded-xl border bg-card overflow-hidden">
      <div className="p-4 space-y-3">
        <div className="flex items-start justify-between gap-3">
          <div className="min-w-0 space-y-1">
            <div className="flex items-center gap-2 flex-wrap">
              <Badge variant="outline" className={cn('text-[10px] border', triage.className)}>{triage.label}</Badge>
              {publication.court_acronym && (
                <span className="text-[11px] font-semibold text-foreground/70 flex items-center gap-1">
                  <Building2 className="h-3 w-3" /> {publication.court_acronym}
                </span>
              )}
              <span className="text-[11px] text-muted-foreground flex items-center gap-1">
                <CalendarClock className="h-3 w-3" /> {formatPublicationDate(publication.available_date)}
              </span>
            </div>
            <p className="text-sm font-medium text-foreground">{publication.communication_type || 'Comunicação'}</p>
            <p className="text-xs text-muted-foreground font-mono">{publication.cnj_number || 'Processo não informado'}</p>
          </div>
          {publication.raw_source_url && (
            <Button variant="ghost" size="icon" className="h-7 w-7 flex-shrink-0" asChild>
              <a href={publication.raw_source_url} target="_blank" rel="noopener noreferrer" title="Abrir no DJEN">
                <ExternalLink className="h-3.5 w-3.5" />
              </a>
            </Button>
          )}
        </div>

        {hasCase && (
          <button
            onClick={() => onOpenCase(publication)}
            className="inline-flex items-center gap-1.5 text-[11px] font-medium text-primary hover:underline"
          >
            <Link2 className="h-3 w-3" /> {caseTitle || 'Processo vinculado'}
          </button>
        )}

        <div className={cn('text-[13px] leading-relaxed text-foreground/85 whitespace-pre-wrap', !expanded && 'max-h-24 overflow-hidden')}>
          {expanded ? publication.content_text : publicationExcerpt(publication.content_text, 260)}
        </div>

        <div className="flex items-center justify-between gap-2 pt-1">
          <button
            onClick={onToggle}
            className="text-[11px] font-medium text-primary hover:underline inline-flex items-center gap-1"
          >
            {expanded ? <><ChevronUp className="h-3 w-3" /> Recolher teor</> : <><ChevronDown className="h-3 w-3" /> Ler teor integral</>}
          </button>
          <div className="flex flex-wrap items-center gap-1.5">
            <Button size="sm" variant="outline" className="h-7 text-[11px]" onClick={() => setAiOpen(true)}>
              <Sparkles className="h-3 w-3 mr-1" /> Analisar com IA
            </Button>
            {canAct && (
              <>
                <Button size="sm" variant="outline" className="h-7 text-[11px]" onClick={onCreateDeadline}>
                  <CalendarClock className="h-3 w-3 mr-1" /> Criar prazo
                </Button>
                {!hasCase && (
                  <Button size="sm" variant="outline" className="h-7 text-[11px]" onClick={onCreateCase}>
                    <FilePlus2 className="h-3 w-3 mr-1" /> Cadastrar processo
                  </Button>
                )}
                {publication.triage_status !== 'lida' && (
                  <Button size="sm" variant="ghost" className="h-7 text-[11px]" onClick={onMarkRead}>
                    <CheckCheck className="h-3 w-3 mr-1" /> Lida
                  </Button>
                )}
                {publication.triage_status !== 'descartada' && (
                  <Button size="sm" variant="ghost" className="h-7 text-[11px] text-muted-foreground" onClick={onDiscard}>
                    <XCircle className="h-3 w-3 mr-1" /> Descartar
                  </Button>
                )}
              </>
            )}
          </div>
        </div>
      </div>
    </article>

    <AiActionDialog
      open={aiOpen}
      onClose={() => setAiOpen(false)}
      taskType="publication_analysis"
      resourceId={publication.id}
      onUseSuggestion={onAiSuggestion ? (suggestion) => onAiSuggestion(publication, suggestion) : undefined}
    />
    </>
  );
}
