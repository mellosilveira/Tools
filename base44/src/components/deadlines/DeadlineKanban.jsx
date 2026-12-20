import React from 'react';
import { ChevronLeft, ChevronRight, CalendarClock } from 'lucide-react';
import { Button } from '@/components/ui/button';
import { cn } from '@/lib/utils';
import { DeadlineUrgencyBadge } from './DeadlineBadges';
import { DEADLINE_STATUS, formatDeadlineDate, getUrgency } from '@/lib/deadlineCalculator';

const COLUMNS = ['pendente', 'em_andamento', 'aguardando_revisao', 'cumprido'];

export default function DeadlineKanban({ deadlines, onSelect, onStatusChange }) {
  const columnItems = (status) => deadlines
    .filter(deadline => deadline.status === status)
    .sort((a, b) => new Date(a.fatal_due_date) - new Date(b.fatal_due_date));

  const move = (deadline, direction) => {
    const index = COLUMNS.indexOf(deadline.status);
    const nextIndex = index + direction;
    if (nextIndex < 0 || nextIndex >= COLUMNS.length) return;
    onStatusChange?.(deadline, COLUMNS[nextIndex]);
  };

  return (
    <div className="grid grid-cols-1 md:grid-cols-2 xl:grid-cols-4 gap-3">
      {COLUMNS.map((status, columnIndex) => {
        const items = columnItems(status);
        return (
          <div key={status} className="rounded-xl border bg-muted/20 p-2 space-y-2 min-h-[180px]">
            <div className="flex items-center justify-between px-1.5 py-1">
              <span className="text-xs font-semibold uppercase tracking-wider text-muted-foreground">
                {DEADLINE_STATUS[status].label}
              </span>
              <span className="text-[11px] text-muted-foreground">{items.length}</span>
            </div>

            {items.length === 0 ? (
              <div className="py-8 text-center text-[11px] text-muted-foreground/70">Nenhum item</div>
            ) : items.map(deadline => (
              <div
                key={deadline.id}
                className="rounded-lg border bg-card p-2.5 space-y-1.5 cursor-pointer hover:shadow-sm transition-shadow"
                onClick={() => onSelect?.(deadline)}
              >
                <div className="flex items-center gap-1.5 flex-wrap">
                  <DeadlineUrgencyBadge urgency={getUrgency(deadline)} />
                </div>
                <p className="text-xs font-medium leading-snug line-clamp-2">{deadline.title}</p>
                <p className="text-[10px] text-muted-foreground truncate">
                  {deadline.client_name || deadline.case_title || 'Sem vínculo'}
                </p>
                <p className="text-[10px] text-muted-foreground flex items-center gap-1">
                  <CalendarClock className="h-3 w-3" /> {formatDeadlineDate(deadline.fatal_due_date)}
                </p>
                <div className="flex items-center justify-between pt-1">
                  <Button
                    variant="ghost"
                    size="icon"
                    className="h-6 w-6"
                    disabled={columnIndex === 0}
                    onClick={(event) => { event.stopPropagation(); move(deadline, -1); }}
                  >
                    <ChevronLeft className="h-3.5 w-3.5" />
                  </Button>
                  <Button
                    variant="ghost"
                    size="icon"
                    className={cn('h-6 w-6', columnIndex === COLUMNS.length - 1 && 'invisible')}
                    onClick={(event) => { event.stopPropagation(); move(deadline, 1); }}
                  >
                    <ChevronRight className="h-3.5 w-3.5" />
                  </Button>
                </div>
              </div>
            ))}
          </div>
        );
      })}
    </div>
  );
}
