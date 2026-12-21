import React, { useMemo, useState } from 'react';
import {
  addMonths, eachDayOfInterval, endOfMonth, endOfWeek, format,
  isSameDay, isSameMonth, startOfMonth, startOfWeek, subMonths,
} from 'date-fns';
import { ptBR } from 'date-fns/locale';
import { Button } from '@/components/ui/button';
import { ChevronLeft, ChevronRight, CalendarDays } from 'lucide-react';
import { cn } from '@/lib/utils';
import { URGENCY, formatDeadlineDate, getUrgency } from '@/lib/deadlineCalculator';

const WEEKDAYS = ['Dom', 'Seg', 'Ter', 'Qua', 'Qui', 'Sex', 'Sáb'];

export default function DeadlineCalendar({ deadlines, onSelect }) {
  const [cursor, setCursor] = useState(new Date());
  const [mode, setMode] = useState('month');

  const days = useMemo(() => {
    if (mode === 'week') {
      return eachDayOfInterval({
        start: startOfWeek(cursor, { weekStartsOn: 0 }),
        end: endOfWeek(cursor, { weekStartsOn: 0 }),
      });
    }
    return eachDayOfInterval({
      start: startOfWeek(startOfMonth(cursor), { weekStartsOn: 0 }),
      end: endOfWeek(endOfMonth(cursor), { weekStartsOn: 0 }),
    });
  }, [cursor, mode]);

  const byDay = useMemo(() => {
    const map = {};
    deadlines.forEach((deadline) => {
      if (!deadline.fatal_due_date) return;
      const key = String(deadline.fatal_due_date).slice(0, 10);
      if (!map[key]) map[key] = [];
      map[key].push(deadline);
    });
    return map;
  }, [deadlines]);

  const move = (direction) => setCursor(prev => (mode === 'week' && direction === 1
    ? new Date(prev.getTime() + 7 * 86400000)
    : mode === 'week' && direction === -1
      ? new Date(prev.getTime() - 7 * 86400000)
      : direction === 1 ? addMonths(prev, 1) : subMonths(prev, 1)));

  return (
    <div className="rounded-xl border bg-card">
      <div className="flex flex-wrap items-center justify-between gap-2 p-3 border-b">
        <div className="flex items-center gap-2">
          <Button variant="ghost" size="icon" onClick={() => move(-1)}><ChevronLeft className="h-4 w-4" /></Button>
          <span className="text-sm font-medium capitalize min-w-[160px] text-center">
            {format(cursor, mode === 'week' ? "'Semana de' dd 'de' MMM" : "MMMM 'de' yyyy", { locale: ptBR })}
          </span>
          <Button variant="ghost" size="icon" onClick={() => move(1)}><ChevronRight className="h-4 w-4" /></Button>
          <Button variant="ghost" size="sm" onClick={() => setCursor(new Date())}>Hoje</Button>
        </div>
        <div className="flex items-center gap-1 rounded-lg bg-muted p-1">
          {[{ key: 'month', label: 'Mês' }, { key: 'week', label: 'Semana' }].map(option => (
            <button
              key={option.key}
              onClick={() => setMode(option.key)}
              className={cn(
                'px-2.5 py-1 rounded-md text-xs font-medium transition-colors',
                mode === option.key ? 'bg-background shadow-sm' : 'text-muted-foreground'
              )}
            >
              {option.label}
            </button>
          ))}
        </div>
      </div>

      <div className="grid grid-cols-7 border-b bg-muted/40">
        {WEEKDAYS.map(day => (
          <div key={day} className="px-2 py-1.5 text-[10px] uppercase tracking-wider text-muted-foreground text-center font-medium">
            {day}
          </div>
        ))}
      </div>

      <div className="grid grid-cols-7">
        {days.map(day => {
          const key = format(day, 'yyyy-MM-dd');
          const items = byDay[key] || [];
          const outside = mode === 'month' && !isSameMonth(day, cursor);
          return (
            <div
              key={key}
              className={cn(
                'border-b border-r min-h-[92px] p-1.5 space-y-1',
                outside && 'bg-muted/20',
                isSameDay(day, new Date()) && 'bg-primary/5'
              )}
            >
              <div className={cn('text-[11px] font-medium', outside ? 'text-muted-foreground/40' : 'text-muted-foreground')}>
                {format(day, 'dd')}
              </div>
              {items.slice(0, 3).map(deadline => {
                const urgency = getUrgency(deadline);
                return (
                  <button
                    key={deadline.id}
                    onClick={() => onSelect?.(deadline)}
                    className={cn(
                      'w-full text-left text-[10px] leading-tight px-1.5 py-1 rounded border truncate',
                      URGENCY[urgency]?.className || 'bg-muted text-muted-foreground border-border'
                    )}
                    title={`${deadline.title} · ${formatDeadlineDate(deadline.fatal_due_date)}`}
                  >
                    {deadline.title}
                  </button>
                );
              })}
              {items.length > 3 && (
                <p className="text-[10px] text-muted-foreground px-1">+{items.length - 3} mais</p>
              )}
            </div>
          );
        })}
      </div>

      {deadlines.length === 0 && (
        <div className="py-10 text-center">
          <CalendarDays className="h-8 w-8 text-muted-foreground/25 mx-auto mb-2" />
          <p className="text-sm text-muted-foreground">Nenhum prazo no período filtrado</p>
        </div>
      )}
    </div>
  );
}
