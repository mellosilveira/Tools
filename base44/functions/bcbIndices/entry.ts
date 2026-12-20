import { createClientFromRequest } from 'npm:@base44/sdk@0.8.54';

const SERIES = {
  ipca: { code: 433, label: 'IPCA' },
  igpm: { code: 189, label: 'IGP-M' },
  selic: { code: 11, label: 'Selic' },
  cdi: { code: 12, label: 'CDI' },
};

const TIMEOUT_MS = 15000;
const json = (body, status = 200) => Response.json(body, { status });

function toBrDate(value) {
  const raw = String(value || '').slice(0, 10);
  const match = raw.match(/^(\d{4})-(\d{2})-(\d{2})$/);
  if (!match) return null;
  return `${match[3]}/${match[2]}/${match[1]}`;
}

function monthKey(brDate) {
  const parts = String(brDate || '').split('/');
  if (parts.length !== 3) return null;
  return `${parts[1]}/${parts[2]}`;
}

function daysBetween(startIso, endIso) {
  const start = new Date(`${startIso}T00:00:00`);
  const end = new Date(`${endIso}T00:00:00`);
  const diff = Math.round((end - start) / 86400000);
  return Number.isFinite(diff) && diff > 0 ? diff : 0;
}

const round = (value) => Math.round((Number(value) + Number.EPSILON) * 100) / 100;

export default async function (req) {
  const base44 = createClientFromRequest(req);

  let user = null;
  try {
    user = await base44.auth.me();
  } catch (error) {
    if (error?.status !== 401) throw error;
  }
  if (!user) return json({ ok: false, error: 'Não autenticado.' }, 401);

  let body = {};
  try {
    body = await req.json();
  } catch {
    body = {};
  }

  const indexKey = String(body.index || 'ipca').toLowerCase();
  const series = SERIES[indexKey];
  if (!series) return json({ ok: false, error: 'Índice não suportado. Use IPCA, IGP-M, Selic ou CDI.' }, 400);

  const originalValue = Number(body.valor);
  const dataInicial = toBrDate(body.data_inicial);
  const dataFinal = toBrDate(body.data_final);
  const monthlyInterest = Number(body.juros_mensal || 0);

  if (!Number.isFinite(originalValue) || originalValue <= 0) {
    return json({ ok: false, error: 'Informe um valor original maior que zero.' }, 400);
  }
  if (!dataInicial || !dataFinal) {
    return json({ ok: false, error: 'Informe as datas inicial e final no formato correto.' }, 400);
  }

  const startIso = String(body.data_inicial).slice(0, 10);
  const endIso = String(body.data_final).slice(0, 10);
  if (new Date(endIso) <= new Date(startIso)) {
    return json({ ok: false, error: 'A data final deve ser posterior à data inicial.' }, 400);
  }

  const url = `https://api.bcb.gov.br/dados/serie/bcdata.sgs.${series.code}/dados?formato=json`
    + `&dataInicial=${encodeURIComponent(dataInicial)}&dataFinal=${encodeURIComponent(dataFinal)}`;

  const controller = new AbortController();
  const timer = setTimeout(() => controller.abort(), TIMEOUT_MS);

  let rows = [];
  try {
    const response = await fetch(url, {
      headers: { Accept: 'application/json', 'User-Agent': 'Mozilla/5.0 (compatible; JurisVault/1.0)' },
      signal: controller.signal,
    });
    if (!response.ok) {
      return json({ ok: false, error: `O Banco Central respondeu com erro ${response.status}. Tente novamente em instantes.` }, 200);
    }
    const payload = await response.json();
    rows = Array.isArray(payload) ? payload : [];
  } catch (error) {
    const message = error?.name === 'AbortError'
      ? 'A consulta ao Banco Central excedeu 15 segundos. Tente novamente.'
      : 'Não foi possível consultar a API do Banco Central (SGS) agora.';
    return json({ ok: false, error: message }, 200);
  } finally {
    clearTimeout(timer);
  }

  if (!rows.length) {
    return json({
      ok: false,
      error: 'O Banco Central ainda não publicou índices para o período informado. Ajuste as datas e tente novamente.',
    }, 200);
  }

  const entries = rows
    .map((row) => ({
      date: String(row.data || ''),
      value: Number(String(row.valor || '0').replace(',', '.')),
    }))
    .filter((row) => Number.isFinite(row.value));

  if (!entries.length) {
    return json({ ok: false, error: 'Os índices retornados pelo Banco Central não puderam ser interpretados.' }, 200);
  }

  const factor = entries.reduce((acc, entry) => acc * (1 + entry.value / 100), 1);
  const correction = originalValue * (factor - 1);
  const correctionPct = (factor - 1) * 100;

  const days = daysBetween(startIso, endIso);
  const months = round(days / 30);
  const interest = monthlyInterest > 0 ? originalValue * (monthlyInterest / 100) * months : 0;
  const total = originalValue + correction + interest;

  const monthly = new Map();
  entries.forEach((entry) => {
    const key = monthKey(entry.date);
    if (!key) return;
    const current = monthly.get(key) || { period: key, factor: 1, days: 0 };
    current.factor *= 1 + entry.value / 100;
    current.days += 1;
    monthly.set(key, current);
  });

  const summaryRows = Array.from(monthly.values()).map((item) => ({
    period: item.period,
    pct: round((item.factor - 1) * 100),
    entries: item.days,
  }));

  return json({
    ok: true,
    index: indexKey,
    index_label: series.label,
    series_code: series.code,
    valor_original: round(originalValue),
    factor: Math.round(factor * 100000000) / 100000000,
    correction: round(correction),
    correction_pct: round(correctionPct),
    interest: round(interest),
    interest_months: months,
    monthly_interest: round(monthlyInterest),
    total: round(total),
    entries_count: entries.length,
    first_entry: entries[0]?.date || '',
    last_entry: entries[entries.length - 1]?.date || '',
    rows: summaryRows,
    source: 'Banco Central do Brasil — SGS',
  });
}
