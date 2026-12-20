import { addDays, differenceInCalendarDays, format, isWeekend, parseISO, startOfDay } from 'date-fns';

export const DEADLINE_TYPES = {
  prazo_fatal: 'Prazo fatal',
  prazo_interno: 'Prazo interno',
  audiencia: 'Audiência',
  pericia: 'Perícia',
  vencimento_contrato: 'Vencimento de contrato',
  diligencia: 'Diligência',
};

export const COUNTING_RULES = {
  dias_uteis_cpc: 'Dias úteis (CPC)',
  dias_uteis_clt: 'Dias úteis (CLT)',
  dias_corridos: 'Dias corridos',
  data_fixa: 'Data fixa',
};

export const DEADLINE_STATUS = {
  pendente: { label: 'Pendente', className: 'bg-slate-100 text-slate-700 border-slate-200' },
  em_andamento: { label: 'Em andamento', className: 'bg-blue-100 text-blue-700 border-blue-200' },
  aguardando_revisao: { label: 'Aguardando revisão', className: 'bg-amber-100 text-amber-700 border-amber-200' },
  cumprido: { label: 'Cumprido', className: 'bg-emerald-100 text-emerald-700 border-emerald-200' },
  perdido: { label: 'Perdido', className: 'bg-red-100 text-red-700 border-red-200' },
  cancelado: { label: 'Cancelado', className: 'bg-muted text-muted-foreground border-border' },
};

export const DEADLINE_PRIORITY = {
  baixa: { label: 'Baixa', className: 'bg-slate-100 text-slate-600 border-slate-200' },
  media: { label: 'Média', className: 'bg-blue-100 text-blue-700 border-blue-200' },
  alta: { label: 'Alta', className: 'bg-orange-100 text-orange-700 border-orange-200' },
  critica: { label: 'Crítica', className: 'bg-red-100 text-red-700 border-red-200' },
};

export const URGENCY = {
  atrasado: { label: 'ATRASADO', className: 'bg-red-600 text-white border-red-600' },
  hoje: { label: 'VENCE HOJE', className: 'bg-amber-500 text-white border-amber-500' },
  tres_dias: { label: 'PRÓXIMOS 3 DIAS', className: 'bg-orange-100 text-orange-700 border-orange-200' },
  semana: { label: 'ESTA SEMANA', className: 'bg-blue-100 text-blue-700 border-blue-200' },
  futuro: { label: 'Programado', className: 'bg-muted text-muted-foreground border-border' },
};

const CLOSED_STATUSES = ['cumprido', 'cancelado', 'perdido'];

const toISODate = (date) => format(date, 'yyyy-MM-dd');

const isRecessoForense = (date) => {
  const month = date.getMonth() + 1;
  const day = date.getDate();
  return (month === 12 && day >= 20) || (month === 1 && day <= 20);
};

export function buildHolidaySet(holidays = []) {
  const set = new Set();
  holidays.forEach((holiday) => {
    if (!holiday?.date) return;
    if (holiday.recurring === false) set.add(holiday.date.slice(0, 10));
    else set.add(holiday.date.slice(5, 10));
  });
  return set;
}

const isHoliday = (date, holidaySet) =>
  holidaySet.has(toISODate(date).slice(5)) || holidaySet.has(toISODate(date));

const isBusinessDay = (date, holidaySet, skipRecesso) =>
  !isWeekend(date) && !isHoliday(date, holidaySet) && !(skipRecesso && isRecessoForense(date));

/**
 * Calcula a data fatal de um prazo a partir da publicação.
 * Retorna string 'yyyy-MM-dd' ou null.
 */
export function computeFatalDate({ publicationDate, daysCount, countingRule, holidays = [] }) {
  if (!publicationDate || countingRule === 'data_fixa') return null;
  const days = Number(daysCount);
  if (!days || days <= 0) return null;

  const holidaySet = buildHolidaySet(holidays);
  const start = startOfDay(parseISO(publicationDate));

  if (countingRule === 'dias_corridos') {
    let target = addDays(start, days);
    while (isWeekend(target) || isHoliday(target, holidaySet)) target = addDays(target, 1);
    return toISODate(target);
  }

  const skipRecesso = countingRule === 'dias_uteis_cpc';
  let cursor = addDays(start, 1);
  let counted = 0;
  while (counted < days) {
    if (isBusinessDay(cursor, holidaySet, skipRecesso)) counted += 1;
    if (counted === days) break;
    cursor = addDays(cursor, 1);
  }
  return toISODate(cursor);
}

/** Sugere prazo interno: 2 dias úteis antes do fatal. */
export function suggestInternalDate(fatalDate, holidays = []) {
  if (!fatalDate) return null;
  const holidaySet = buildHolidaySet(holidays);
  let cursor = startOfDay(parseISO(fatalDate));
  let counted = 0;
  while (counted < 2) {
    cursor = addDays(cursor, -1);
    if (isBusinessDay(cursor, holidaySet, true)) counted += 1;
  }
  return toISODate(cursor);
}

const toDate = (value) => (typeof value === 'string' ? parseISO(value) : new Date(value));

export function getUrgency(deadline) {
  if (!deadline?.fatal_due_date) return null;
  if (CLOSED_STATUSES.includes(deadline.status)) return null;
  const due = startOfDay(toDate(deadline.fatal_due_date));
  const today = startOfDay(new Date());
  const diff = differenceInCalendarDays(due, today);
  if (diff < 0) return 'atrasado';
  if (diff === 0) return 'hoje';
  if (diff <= 3) return 'tres_dias';
  if (diff <= 7) return 'semana';
  return 'futuro';
}

export const isOpenDeadline = (deadline) => !CLOSED_STATUSES.includes(deadline?.status);

export const differenceInCalendarDaysSafe = (value) => {
  if (!value) return null;
  const date = toDate(value);
  if (Number.isNaN(date.getTime())) return null;
  return differenceInCalendarDays(date, new Date());
};

export const formatDeadlineDate = (value, withTime = true) => {
  if (!value) return '—';
  const date = toDate(value);
  if (Number.isNaN(date.getTime())) return '—';
  return format(date, withTime ? "dd/MM/yyyy 'às' HH:mm" : 'dd/MM/yyyy');
};
