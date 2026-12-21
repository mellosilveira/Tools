import { addMonths, format, isBefore, parseISO, startOfDay, startOfMonth, subMonths } from 'date-fns';
import { ptBR } from 'date-fns/locale';

export const TRANSACTION_TYPES = {
  receita_honorario: { label: 'Honorários', kind: 'receita' },
  receita_exito: { label: 'Êxito', kind: 'receita' },
  receita_sucumbencia: { label: 'Sucumbência', kind: 'receita' },
  reembolso_custa: { label: 'Reembolso de custa', kind: 'receita' },
  despesa_custa_processual: { label: 'Custa processual', kind: 'despesa' },
  despesa_operacional: { label: 'Despesa operacional', kind: 'despesa' },
};

export const CATEGORIES = [
  'Honorários Iniciais',
  'Partido Mensal',
  'Êxito',
  'Sucumbência',
  'Custas Judiciais',
  'Diligência/Correspondente',
  'Perícia',
  'Despesa Administrativa',
  'Impostos',
  'Repasse',
];

export const TRANSACTION_STATUS = {
  pendente: { label: 'Pendente', className: 'bg-amber-100 text-amber-700 border-amber-200' },
  pago: { label: 'Pago', className: 'bg-emerald-100 text-emerald-700 border-emerald-200' },
  atrasado: { label: 'Atrasado', className: 'bg-red-100 text-red-700 border-red-200' },
  cancelado: { label: 'Cancelado', className: 'bg-muted text-muted-foreground border-border' },
};

export const PAYMENT_METHODS = {
  pix: 'PIX',
  boleto: 'Boleto',
  transferencia: 'Transferência',
  cartao: 'Cartão',
  dinheiro: 'Dinheiro',
  outro: 'Outro',
};

export const BILLING_MODELS = {
  fixo_parcelado: 'Fixo parcelado',
  partido_mensal: 'Partido mensal',
  exito_quota_litis: 'Êxito / quota litis',
  hora_timesheet: 'Por hora (timesheet)',
  hibrido: 'Híbrido',
};

export const AGREEMENT_STATUS = {
  ativo: { label: 'Ativo', className: 'bg-emerald-100 text-emerald-700 border-emerald-200' },
  quitado: { label: 'Quitado', className: 'bg-blue-100 text-blue-700 border-blue-200' },
  inadimplente: { label: 'Inadimplente', className: 'bg-red-100 text-red-700 border-red-200' },
  encerrado: { label: 'Encerrado', className: 'bg-muted text-muted-foreground border-border' },
};

export const BILLING_STATUS = {
  nao_faturado: { label: 'Não faturado', className: 'bg-amber-100 text-amber-700 border-amber-200' },
  faturado: { label: 'Faturado', className: 'bg-emerald-100 text-emerald-700 border-emerald-200' },
  nao_cobravel: { label: 'Não cobrável', className: 'bg-muted text-muted-foreground border-border' },
};

export const formatBRL = (value) =>
  new Intl.NumberFormat('pt-BR', { style: 'currency', currency: 'BRL' }).format(Number(value) || 0);

export const toDate = (value) => {
  if (!value) return null;
  const date = typeof value === 'string' ? parseISO(value) : new Date(value);
  return Number.isNaN(date.getTime()) ? null : date;
};

export const formatFinanceDate = (value) => {
  const date = toDate(value);
  return date ? format(date, 'dd/MM/yyyy', { locale: ptBR }) : '—';
};

export const isRevenue = (transaction) =>
  TRANSACTION_TYPES[transaction?.transaction_type]?.kind === 'receita';

export const isOpenTransaction = (transaction) =>
  ['pendente', 'atrasado'].includes(transaction?.status);

// Status efetivo: pendente com vencimento passado aparece como atrasado
export const effectiveStatus = (transaction) => {
  if (!transaction) return 'pendente';
  if (transaction.status !== 'pendente') return transaction.status;
  const due = toDate(transaction.due_date);
  if (due && isBefore(due, startOfDay(new Date()))) return 'atrasado';
  return 'pendente';
};

export const transactionStatus = (transaction) =>
  TRANSACTION_STATUS[effectiveStatus(transaction)] || TRANSACTION_STATUS.pendente;

export const monthBuckets = (count = 6) => {
  const now = startOfMonth(new Date());
  return Array.from({ length: count }, (_, index) => {
    const start = subMonths(now, count - 1 - index);
    const end = addMonths(start, 1);
    return {
      key: format(start, 'yyyy-MM'),
      label: format(start, 'MMM', { locale: ptBR }).replace('.', ''),
      start,
      end,
    };
  });
};

export const monthRange = (reference = new Date()) => ({
  start: startOfMonth(reference),
  end: addMonths(startOfMonth(reference), 1),
});

export const isWithinRange = (value, range) => {
  const date = toDate(value);
  if (!date) return false;
  return !isBefore(date, range.start) && isBefore(date, range.end);
};

export const formatHours = (minutes) => {
  const total = Number(minutes) || 0;
  const hours = Math.floor(total / 60);
  const mins = Math.round(total % 60);
  return `${hours}h${String(mins).padStart(2, '0')}`;
};

export const entryAmount = (entry) => {
  if (typeof entry?.calculated_amount === 'number') return entry.calculated_amount;
  const rate = Number(entry?.hourly_rate) || 0;
  return Math.round(((Number(entry?.duration_minutes) || 0) / 60) * rate * 100) / 100;
};

export const toCSV = (rows, headers) => {
  const escape = (value) => `"${String(value ?? '').replace(/"/g, '""')}"`;
  const lines = [headers.map(escape).join(';')];
  rows.forEach(row => lines.push(row.map(escape).join(';')));
  return lines.join('\n');
};

export const downloadCSV = (filename, content) => {
  const blob = new Blob([`\uFEFF${content}`], { type: 'text/csv;charset=utf-8;' });
  const url = URL.createObjectURL(blob);
  const link = document.createElement('a');
  link.href = url;
  link.download = filename;
  document.body.appendChild(link);
  link.click();
  document.body.removeChild(link);
  URL.revokeObjectURL(url);
};

export const buildInstallments = (agreement) => {
  const model = agreement.billing_model;
  if (!['fixo_parcelado', 'partido_mensal'].includes(model)) return [];
  const count = Math.max(1, Number(agreement.installments_count) || (model === 'partido_mensal' ? 12 : 1));
  const total = Number(agreement.total_value) || 0;
  const perInstallment = model === 'partido_mensal' ? total : Math.round((total / count) * 100) / 100;
  const base = toDate(agreement.first_due_date) || startOfMonth(new Date());

  return Array.from({ length: count }, (_, index) => {
    const isLast = index === count - 1;
    const amount = model === 'partido_mensal'
      ? perInstallment
      : (isLast ? Math.round((total - perInstallment * (count - 1)) * 100) / 100 : perInstallment);
    return {
      amount,
      due_date: format(addMonths(base, index), 'yyyy-MM-dd'),
      label: count > 1 ? `${index + 1}/${count}` : 'parcela única',
    };
  });
};
