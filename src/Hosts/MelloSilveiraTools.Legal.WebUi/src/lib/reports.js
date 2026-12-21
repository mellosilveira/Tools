import { addMonths, startOfMonth, startOfYear } from 'date-fns';
import { effectiveStatus, isRevenue, isWithinRange, toDate } from './finance';

export const RISK_LEVELS = {
  nao_avaliado: { label: 'Não avaliado', className: 'bg-muted text-muted-foreground border-border', chart: 'hsl(var(--muted-foreground))' },
  remoto: { label: 'Remoto', className: 'bg-emerald-50 text-emerald-700 border-emerald-200', chart: '#10b981' },
  possivel: { label: 'Possível', className: 'bg-amber-50 text-amber-700 border-amber-200', chart: '#f59e0b' },
  provavel: { label: 'Provável', className: 'bg-red-50 text-red-700 border-red-200', chart: '#ef4444' },
};

export const OUTCOME_STATUS = {
  em_andamento: { label: 'Em andamento', className: 'bg-sky-50 text-sky-700 border-sky-200' },
  ganho: { label: 'Ganho', className: 'bg-emerald-50 text-emerald-700 border-emerald-200' },
  acordo: { label: 'Acordo', className: 'bg-purple-50 text-purple-700 border-purple-200' },
  perdido: { label: 'Perdido', className: 'bg-red-50 text-red-700 border-red-200' },
  extinto_sem_merito: { label: 'Extinto sem mérito', className: 'bg-muted text-muted-foreground border-border' },
};

export const CLOSED_OUTCOMES = ['ganho', 'acordo', 'perdido', 'extinto_sem_merito'];

export const PERIOD_OPTIONS = [
  { value: 'mes_atual', label: 'Mês atual' },
  { value: '3m', label: 'Últimos 3 meses' },
  { value: '6m', label: 'Últimos 6 meses' },
  { value: '12m', label: 'Últimos 12 meses' },
  { value: 'ano', label: 'Ano atual' },
  { value: 'tudo', label: 'Todo o período' },
];

export const buildRange = (period) => {
  const now = new Date();
  switch (period) {
    case 'mes_atual':
      return { start: startOfMonth(now), end: addMonths(startOfMonth(now), 1) };
    case '3m':
      return { start: startOfMonth(addMonths(now, -2)), end: addMonths(startOfMonth(now), 1) };
    case '6m':
      return { start: startOfMonth(addMonths(now, -5)), end: addMonths(startOfMonth(now), 1) };
    case '12m':
      return { start: startOfMonth(addMonths(now, -11)), end: addMonths(startOfMonth(now), 1) };
    case 'ano':
      return { start: startOfYear(now), end: addMonths(startOfMonth(now), 1) };
    default:
      return null;
  }
};

export const withinRange = (value, range) => (!range ? true : isWithinRange(value, range));

export const sumBy = (rows, pick) => rows.reduce((total, row) => total + (Number(pick(row)) || 0), 0);

export const computePortfolio = (cases) => {
  const active = cases.filter(item => item.status === 'ativo');
  const provisioned = { provavel: 0, possivel: 0, remoto: 0 };
  cases.forEach(item => {
    if (provisioned[item.risk_level] !== undefined) {
      provisioned[item.risk_level] += Number(item.provisioned_value) || 0;
    }
  });
  const closed = cases.filter(item => CLOSED_OUTCOMES.includes(item.outcome_status));
  const success = closed.filter(item => ['ganho', 'acordo'].includes(item.outcome_status));

  const areaMap = new Map();
  cases.forEach(item => {
    const area = item.practice_area || 'Outro';
    const entry = areaMap.get(area) || { area, count: 0, value: 0 };
    entry.count += 1;
    entry.value += Number(item.case_value) || 0;
    areaMap.set(area, entry);
  });

  return {
    activeCount: active.length,
    totalValue: sumBy(cases, item => item.case_value),
    provisioned,
    totalProvisioned: provisioned.provavel + provisioned.possivel + provisioned.remoto,
    closedCount: closed.length,
    successCount: success.length,
    successRate: closed.length ? Math.round((success.length / closed.length) * 100) : 0,
    byArea: [...areaMap.values()].sort((a, b) => b.count - a.count),
    byRisk: ['provavel', 'possivel', 'remoto'].map(key => ({
      key,
      label: RISK_LEVELS[key].label,
      value: provisioned[key],
    })),
  };
};

const blankRow = (key, name) => ({
  key,
  name,
  received: 0,
  receivable: 0,
  overdue: 0,
  costs: 0,
  minutes: 0,
});

const finalizeRow = (row) => {
  const net = row.received + row.receivable - row.costs;
  const hours = row.minutes / 60;
  return {
    ...row,
    net,
    hours,
    hourly: hours > 0 ? net / hours : 0,
    highEffort: hours >= 20 && (net <= 0 || row.overdue > 0),
  };
};

export const computeProfitability = ({ cases, transactions, timeEntries, range, clientId }) => {
  const caseIds = new Set(cases.map(item => item.id));
  const inScope = (record) => caseIds.has(record.case_id) || (clientId && record.client_id === clientId);

  const clientRows = new Map();
  const caseRows = new Map();

  const clientRow = (transaction) => {
    const key = transaction.client_id || transaction.client_name || 'sem-cliente';
    if (!clientRows.has(key)) {
      clientRows.set(key, blankRow(key, transaction.client_name || 'Sem cliente vinculado'));
    }
    return clientRows.get(key);
  };

  const caseRow = (record) => {
    const key = record.case_id || 'sem-processo';
    if (!caseRows.has(key)) {
      const linked = cases.find(item => item.id === record.case_id);
      caseRows.set(key, blankRow(key, linked?.title || record.case_title || 'Sem processo vinculado'));
    }
    return caseRows.get(key);
  };

  transactions
    .filter(item => withinRange(item.paid_at || item.due_date || item.created_at, range) && inScope(item))
    .forEach(item => {
      const targets = [clientRow(item), caseRow(item)];
      targets.forEach(row => {
        if (isRevenue(item)) {
          if (item.status === 'pago') row.received += Number(item.amount) || 0;
          if (['pendente', 'atrasado'].includes(item.status)) row.receivable += Number(item.amount) || 0;
          if (effectiveStatus(item) === 'atrasado') row.overdue += Number(item.amount) || 0;
        } else if (item.transaction_type === 'despesa_custa_processual') {
          row.costs += Number(item.amount) || 0;
        }
      });
    });

  timeEntries
    .filter(item => withinRange(item.entry_date, range) && caseIds.has(item.case_id))
    .forEach(item => {
      const minutes = Number(item.duration_minutes) || 0;
      clientRow({ client_id: item.client_id, client_name: item.client_name }).minutes += minutes;
      caseRow({ case_id: item.case_id, case_title: item.case_title }).minutes += minutes;
    });

  const sortRows = (map) => [...map.values()].map(finalizeRow).sort((a, b) => b.net - a.net);

  return {
    clients: sortRows(clientRows),
    cases: sortRows(caseRows),
    totalHours: [...clientRows.values()].reduce((total, row) => total + row.minutes, 0) / 60,
  };
};

export const computeProductivity = ({ deadlines, tasks, timeEntries, publications, range }) => {
  const people = new Map();
  const ensure = (id, name) => {
    const key = id || `name:${name || 'nao-atribuido'}`;
    if (!people.has(key)) {
      people.set(key, {
        key,
        name: name || 'Não atribuído',
        deadlines: 0,
        onTime: 0,
        late: 0,
        tasks: 0,
        tasksDone: 0,
        minutes: 0,
        publications: 0,
      });
    }
    return people.get(key);
  };

  deadlines
    .filter(item => withinRange(item.fatal_due_date, range))
    .forEach(item => {
      const person = ensure(item.responsible_user_id, item.responsible_name);
      person.deadlines += 1;
      if (item.status === 'cumprido') {
        const due = toDate(item.fatal_due_date);
        const done = toDate(item.completed_at);
        if (done && due && done <= due) person.onTime += 1;
        else person.late += 1;
      } else if (item.status === 'perdido') {
        person.late += 1;
      }
    });

  tasks
    .filter(item => withinRange(item.completed_at || item.created_at, range))
    .forEach(item => {
      const person = ensure(item.assigned_user_id, item.assigned_user_name);
      person.tasks += 1;
      if (item.status === 'concluida') person.tasksDone += 1;
    });

  timeEntries
    .filter(item => withinRange(item.entry_date, range))
    .forEach(item => {
      ensure(item.user_id, item.user_name).minutes += Number(item.duration_minutes) || 0;
    });

  const findByName = (name) => {
    const target = (name || '').toLowerCase();
    return [...people.values()].find(person => person.name.toLowerCase() === target);
  };

  publications
    .filter(item => withinRange(item.available_date || item.created_at, range))
    .forEach(item => {
      if (item.triage_status === 'nova') return;
      const name = item.lawyer_name || 'Não atribuído';
      const person = findByName(name) || ensure(null, name);
      person.publications += 1;
    });

  const rows = [...people.values()]
    .map(person => {
      const decided = person.onTime + person.late;
      return {
        ...person,
        hours: person.minutes / 60,
        sla: decided ? Math.round((person.onTime / decided) * 100) : null,
      };
    })
    .sort((a, b) => b.tasksDone - a.tasksDone || b.hours - a.hours);

  const totals = rows.reduce((acc, row) => ({
    onTime: acc.onTime + row.onTime,
    late: acc.late + row.late,
    tasksDone: acc.tasksDone + row.tasksDone,
    hours: acc.hours + row.hours,
    publications: acc.publications + row.publications,
  }), { onTime: 0, late: 0, tasksDone: 0, hours: 0, publications: 0 });

  return {
    rows,
    totals: {
      ...totals,
      sla: totals.onTime + totals.late ? Math.round((totals.onTime / (totals.onTime + totals.late)) * 100) : 0,
    },
  };
};
