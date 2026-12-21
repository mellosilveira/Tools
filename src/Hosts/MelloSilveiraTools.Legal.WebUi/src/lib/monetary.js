export const MONETARY_INDEXES = [
  { value: 'ipca', label: 'IPCA (IBGE)', code: 433, kind: 'monthly' },
  { value: 'igpm', label: 'IGP-M (FGV)', code: 189, kind: 'monthly' },
  { value: 'selic', label: 'Selic diária', code: 11, kind: 'daily' },
  { value: 'cdi', label: 'CDI diário', code: 12, kind: 'daily' },
];

export const formatBRL = (value) => Number(value || 0).toLocaleString('pt-BR', {
  style: 'currency',
  currency: 'BRL',
});

export const formatPercent = (value) => `${Number(value || 0).toLocaleString('pt-BR', {
  minimumFractionDigits: 2,
  maximumFractionDigits: 4,
})}%`;

export const formatDateBR = (value) => {
  if (!value) return '—';
  const raw = String(value).slice(0, 10);
  const parts = raw.split('-');
  if (parts.length !== 3) return raw;
  return `${parts[2]}/${parts[1]}/${parts[0]}`;
};

export const buildMemoryText = (result, input, caseTitle) => {
  if (!result) return '';
  const lines = [
    'MEMÓRIA DE CÁLCULO — ATUALIZAÇÃO MONETÁRIA',
    caseTitle ? `Processo: ${caseTitle}` : null,
    `Índice: ${result.index_label} (série SGS ${result.series_code} — Banco Central)`,
    `Período: ${formatDateBR(input.data_inicial)} a ${formatDateBR(input.data_final)}`,
    '',
    `Valor original: ${formatBRL(result.valor_original)}`,
    `Fator acumulado: ${result.factor}`,
    `Correção monetária: ${formatBRL(result.correction)} (${formatPercent(result.correction_pct)})`,
    result.interest > 0
      ? `Juros moratórios simples (${formatPercent(result.monthly_interest)} a.m. por ${result.interest_months} meses): ${formatBRL(result.interest)}`
      : 'Juros moratórios: não aplicados',
    `VALOR TOTAL ATUALIZADO: ${formatBRL(result.total)}`,
    '',
    `Índices considerados: ${result.entries_count} (${result.first_entry} a ${result.last_entry})`,
    'Fonte: Banco Central do Brasil — SGS (séries públicas oficiais).',
    'Cálculo estimativo — conferir critérios da sentença/contrato antes do protocolo.',
  ];
  return lines.filter((line) => line !== null).join('\n');
};
