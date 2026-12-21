import React from 'react';
import { Badge } from '@/components/ui/badge';
import { Button } from '@/components/ui/button';
import { CalendarClock, CheckCircle2, MapPin } from 'lucide-react';
import { DeadlinePriorityBadge, DeadlineStatusBadge, DeadlineUrgencyBadge } from './DeadlineBadges';
import DeadlineWhatsAppButton from './DeadlineWhatsAppButton';
import { DEADLINE_TYPES, formatDeadlineDate, getUrgency, isOpenDeadline } from '@/lib/deadlineCalculator';

export default function DeadlineCard({ deadline, onClick, onComplete }) {
  const urgency = getUrgency(deadline);
  const typeLabel = DEADLINE_TYPES[deadline.deadline_type] || 'Prazo';
  const link = deadline.location_or_link;

  return (
    <div
      className="rounded-xl border bg-card p-4 hover:shadow-sm transition-shadow cursor-pointer"
      onClick={() => onClick?.(deadline)}
    >
      <div className="flex items-start justify-between gap-3">
        <div className="min-w-0 space-y-1">
          <div className="flex items-center gap-2 flex-wrap">
            <DeadlineUrgencyBadge urgency={urgency} />
            <Badge variant="outline" className="text-[10px]">{typeLabel}</Badge>
            <DeadlinePriorityBadge priority={deadline.priority} />
          </div>
          <p className="text-sm font-medium truncate">{deadline.title}</p>
          <p className="text-xs text-muted-foreground truncate">
            {[deadline.client_name, deadline.case_title].filter(Boolean).join(' · ') || 'Sem vínculo'}
          </p>
        </div>
        <DeadlineStatusBadge status={deadline.status} />
      </div>

      <div className="mt-3 flex flex-wrap items-center gap-x-4 gap-y-1 text-xs text-muted-foreground">
        <span className="flex items-center gap-1.5">
          <CalendarClock className="h-3.5 w-3.5" /> {formatDeadlineDate(deadline.fatal_due_date)}
        </span>
        {deadline.responsible_name && <span className="truncate">Resp.: {deadline.responsible_name}</span>}
        {link && (
          <span className="flex items-center gap-1.5 truncate max-w-[220px]">
            <MapPin className="h-3.5 w-3.5" /> {link}
          </span>
        )}
      </div>

      {((onComplete && isOpenDeadline(deadline)) || ['audiencia', 'pericia', 'diligencia'].includes(deadline.deadline_type)) && (
        <div className="mt-3 pt-3 border-t flex items-center justify-between gap-2">
          <DeadlineWhatsAppButton deadline={deadline} />
          {onComplete && isOpenDeadline(deadline) && (
            <Button
              size="sm"
              variant="outline"
              onClick={(event) => { event.stopPropagation(); onComplete(deadline); }}
            >
              <CheckCircle2 className="h-3.5 w-3.5 mr-1.5" /> Registrar cumprimento
            </Button>
          )}
        </div>
      )}
    </div>
  );
}
