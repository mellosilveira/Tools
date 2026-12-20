import React from 'react';
import { useNavigate } from 'react-router-dom';
import { AlertTriangle, CalendarClock, Gavel } from 'lucide-react';
import StatsCard from './StatsCard';
import { getUrgency, isOpenDeadline } from '@/lib/deadlineCalculator';

export default function DeadlineAlerts({ deadlines = [] }) {
  const navigate = useNavigate();
  const open = deadlines.filter(isOpenDeadline);

  const overdue = open.filter(deadline => getUrgency(deadline) === 'atrasado').length;
  const critical = open.filter(deadline => ['hoje', 'tres_dias'].includes(getUrgency(deadline))).length;
  const hearings = open
    .filter(deadline => deadline.deadline_type === 'audiencia' && new Date(deadline.fatal_due_date) >= new Date(new Date().toDateString()))
    .length;

  const items = [
    { title: 'Prazos Atrasados', value: overdue, icon: AlertTriangle, trend: 'Exigem ação imediata' },
    { title: 'Prazos Fatais (hoje + 3 dias)', value: critical, icon: CalendarClock, trend: 'Janela crítica da controladoria' },
    { title: 'Próximas Audiências', value: hearings, icon: Gavel, trend: 'Agenda da equipe' },
  ];

  return (
    <div className="grid grid-cols-1 sm:grid-cols-3 gap-4">
      {items.map(item => (
        <div key={item.title} className="cursor-pointer" onClick={() => navigate('/deadlines')}>
          <StatsCard {...item} />
        </div>
      ))}
    </div>
  );
}
