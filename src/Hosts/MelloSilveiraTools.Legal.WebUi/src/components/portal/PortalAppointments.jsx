import React from 'react';
import { Badge } from '@/components/ui/badge';
import { CalendarClock, MapPin, Video } from 'lucide-react';
import { DEADLINE_TYPES } from '@/lib/deadlineCalculator';

export default function PortalAppointments({ deadlines = [] }) {
  const upcoming = [...deadlines].sort(
    (a, b) => new Date(a.fatal_due_date || 0) - new Date(b.fatal_due_date || 0),
  );

  if (!upcoming.length) {
    return (
      <div className="py-16 text-center rounded-xl border bg-muted/20">
        <CalendarClock className="h-10 w-10 text-muted-foreground/25 mx-auto mb-2" />
        <p className="text-sm text-muted-foreground">Nenhum compromisso agendado</p>
        <p className="text-xs text-muted-foreground mt-1">Audiências e perícias aparecem aqui quando confirmadas.</p>
      </div>
    );
  }

  return (
    <div className="space-y-3">
      {upcoming.map(deadline => {
        const date = new Date(deadline.fatal_due_date);
        const isValid = !Number.isNaN(date.getTime());
        const isLink = deadline.location_or_link && /^https?:/i.test(deadline.location_or_link);
        return (
          <div key={deadline.id} className="rounded-xl border bg-card p-4">
            <div className="flex flex-wrap items-start justify-between gap-2">
              <div className="min-w-0">
                <p className="text-sm font-medium">{deadline.title}</p>
                <p className="text-[11px] text-muted-foreground mt-0.5">{deadline.case_title || deadline.client_name || ''}</p>
              </div>
              <Badge variant="outline" className="text-[10px]">
                {DEADLINE_TYPES[deadline.deadline_type] || 'Compromisso'}
              </Badge>
            </div>

            <div className="mt-2 flex flex-wrap items-center gap-x-4 gap-y-1 text-xs text-muted-foreground">
              <span className="flex items-center gap-1.5">
                <CalendarClock className="h-3.5 w-3.5" />
                {isValid
                  ? date.toLocaleString('pt-BR', { dateStyle: 'short', timeStyle: 'short' })
                  : 'Data a confirmar'}
              </span>
              {deadline.location_or_link && (
                <span className="flex items-center gap-1.5 truncate max-w-full">
                  {isLink ? <Video className="h-3.5 w-3.5" /> : <MapPin className="h-3.5 w-3.5" />}
                  {isLink
                    ? <a href={deadline.location_or_link} target="_blank" rel="noreferrer" className="text-primary hover:underline">Acessar link</a>
                    : <span className="truncate">{deadline.location_or_link}</span>}
                </span>
              )}
            </div>

            {deadline.description && (
              <p className="text-xs text-foreground/80 mt-2 whitespace-pre-wrap">{deadline.description}</p>
            )}
          </div>
        );
      })}
    </div>
  );
}
