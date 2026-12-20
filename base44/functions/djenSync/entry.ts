import { createClientFromRequest } from 'npm:@base44/sdk@0.8.54';

const DJEN_URL = 'https://comunicaapi.pje.jus.br/api/v1/comunicacao';
const TIMEOUT_MS = 15000;

function onlyDigits(value) {
  return String(value ?? '').replace(/\D/g, '');
}

function formatCnj(value) {
  const digits = onlyDigits(value).slice(0, 20);
  if (digits.length !== 20) return String(value ?? '');
  return `${digits.slice(0, 7)}-${digits.slice(7, 9)}.${digits.slice(9, 13)}.${digits.slice(13, 14)}.${digits.slice(14, 16)}.${digits.slice(16, 20)}`;
}

function pick(source, keys) {
  if (!source || typeof source !== 'object') return null;
  for (const key of keys) {
    const value = source[key];
    if (value !== undefined && value !== null && String(value).trim() !== '') return value;
  }
  return null;
}

function normalizeDate(value) {
  const raw = String(value ?? '').slice(0, 10);
  return /^\d{4}-\d{2}-\d{2}$/.test(raw) ? raw : null;
}

function normalize(item, index) {
  const cnjRaw = pick(item, ['numero_processo', 'numeroProcesso', 'numeroprocessocommascara', 'numeroprocessos']);
  const cnjDigits = onlyDigits(Array.isArray(cnjRaw) ? cnjRaw[0] : cnjRaw).slice(0, 20);
  const id = pick(item, ['id', 'numeroComunicacao', 'numero_comunicacao', 'hash', 'codigoComunicacao']);
  const availableDate = normalizeDate(pick(item, ['data_disponibilizacao', 'datadisponibilizacao', 'dataDisponibilizacao']));
  const lawyers = item?.destinatarioadvogados || item?.destinatariosAdvogados || [];
  const firstLawyer = Array.isArray(lawyers) && lawyers.length
    ? (lawyers[0]?.advogado?.nome || lawyers[0]?.nome || null)
    : null;

  return {
    external_id: String(id ?? `${cnjDigits || 'sem-processo'}-${availableDate || 'sem-data'}-${index}`),
    cnj_number: cnjDigits.length === 20 ? formatCnj(cnjDigits) : (cnjDigits || null),
    cnj_digits: cnjDigits || null,
    court_acronym: pick(item, ['siglaTribunal', 'sigla_tribunal', 'tribunal']) || null,
    communication_type: pick(item, ['tipoComunicacao', 'tipo_comunicacao', 'tipoDocumento', 'tipo_documento']) || 'Comunicação',
    available_date: availableDate,
    content_text: pick(item, ['texto', 'content_text', 'conteudo', 'intTeor']) || '',
    raw_source_url: pick(item, ['link', 'raw_source_url', 'url']) || null,
    lawyer_name: firstLawyer,
    court_unit: pick(item, ['nomeOrgao', 'nome_orgao', 'orgao']) || null,
    class_name: pick(item, ['nomeClasse', 'nome_classe', 'classe']) || null,
  };
}

export default async function (req) {
  try {
    const base44 = createClientFromRequest(req);
    const user = await base44.auth.me().catch((error) => (error.status === 401 ? null : Promise.reject(error)));
    if (!user) return Response.json({ error: 'Não autenticado.' }, { status: 401 });

    const body = await req.json().catch(() => ({}));
    const oabNumber = onlyDigits(body.numeroOab);
    const ufOab = String(body.ufOab || '').trim().toUpperCase();
    const numeroProcesso = onlyDigits(body.numeroProcesso);
    const dataInicio = body.dataInicio ? String(body.dataInicio).slice(0, 10) : '';
    const dataFim = body.dataFim ? String(body.dataFim).slice(0, 10) : '';

    if (!oabNumber && !numeroProcesso && !dataInicio) {
      return Response.json({ error: 'Informe uma OAB, um número de processo ou um período de disponibilização.' }, { status: 400 });
    }
    if (oabNumber && ufOab.length !== 2) {
      return Response.json({ error: 'Selecione a UF da OAB consultada.' }, { status: 400 });
    }

    const params = new URLSearchParams();
    if (oabNumber) {
      params.set('numeroOab', oabNumber);
      params.set('ufOab', ufOab);
    }
    if (numeroProcesso) params.set('numeroProcesso', numeroProcesso);
    if (dataInicio) params.set('dataDisponibilizacaoInicio', dataInicio);
    if (dataFim) params.set('dataDisponibilizacaoFim', dataFim);
    params.set('itensPorPagina', String(Math.min(Math.max(Number(body.itensPorPagina) || 30, 1), 100)));
    params.set('pagina', String(Math.max(Number(body.pagina) || 1, 1)));

    let response;
    try {
      response = await fetch(`${DJEN_URL}?${params.toString()}`, {
        headers: {
          Accept: 'application/json',
          'User-Agent': 'Mozilla/5.0 (compatible; JurisVault/1.0)',
        },
        signal: AbortSignal.timeout(TIMEOUT_MS),
      });
    } catch (networkError) {
      const timedOut = networkError?.name === 'TimeoutError' || networkError?.name === 'AbortError';
      return Response.json({
        error: timedOut
          ? 'O DJEN/CNJ não respondeu em 15 segundos. Tente novamente em instantes.'
          : 'Não foi possível alcançar o DJEN/CNJ. Verifique a conexão e tente novamente.',
      }, { status: 504 });
    }

    if (!response.ok) {
      if (response.status === 403) {
        return Response.json({
          error: 'O DJEN/CNJ recusou a conexão a partir deste servidor (restrição de acesso do CloudFront). Tente novamente mais tarde.',
        }, { status: 502 });
      }
      if (response.status === 404) {
        return Response.json({ error: 'Nenhuma comunicação encontrada no DJEN para os filtros informados.' }, { status: 404 });
      }
      return Response.json({
        error: `O DJEN/CNJ está temporariamente instável (HTTP ${response.status}). Tente novamente em instantes.`,
      }, { status: 502 });
    }

    const payload = await response.json().catch(() => null);
    if (!payload) {
      return Response.json({ error: 'O DJEN/CNJ retornou uma resposta inesperada. Tente novamente.' }, { status: 502 });
    }

    const rawItems = Array.isArray(payload)
      ? payload
      : (payload.items || payload.content || payload.data || payload.resultado || []);
    const items = Array.isArray(rawItems) ? rawItems.map(normalize) : [];

    return Response.json({
      items,
      total: Number(payload.total ?? payload.count ?? payload.totalElements ?? items.length) || items.length,
      page: Math.max(Number(body.pagina) || 1, 1),
      hasMore: items.length >= Math.min(Number(body.itensPorPagina) || 30, 100),
    });
  } catch (error) {
    return Response.json({ error: error.message || 'Erro inesperado ao consultar o DJEN.' }, { status: 500 });
  }
}
