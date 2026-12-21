import React from 'react';
import { Badge } from '@/components/ui/badge';
import { cn } from '@/lib/utils';
import { DEADLINE_PRIORITY, DEADLINE_STATUS, URGENCY } from '@/lib/deadlineCalculator';

export function DeadlineUrgencyBadge({ urgency }) {
  if (!urgency) return null;
  const config = URGENCY[urgency] || URGENCY.futuro;
  return (
    <Badge variant="outline" className={cn('text-[10px] font-semibold tracking-wide border', config.className)}>
      {config.label}
    </Badge>
  );
}

export function DeadlineStatusBadge({ status }) {
  const config = DEADLINE_STATUS[status] || DEADLINE_STATUS.pendente;
  return (
    <Badge variant="outline" className={cn('text-[10px] border', config.className)}>
      {config.label}
    </Badge>
  );
}

export function DeadlinePriorityBadge({ priority }) {
  if (!priority) return null;
  const config = DEADLINE_PRIORITY[priority] || DEADLINE_PRIORITY.media;
  return (
    <Badge variant="outline" className={cn('text-[10px] border', config.className)}>
      {config.label}
    </Badge>
  );
}
