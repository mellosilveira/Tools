import { createClientFromRequest } from 'npm:@base44/sdk@0.8.54';

const DATAJUD_BASE = 'https://api-publica.datajud.cnj.jus.br';
const TIMEOUT_MS = 15000;
const DEFAULT_KEY = 'cDZHYzlZa0JadVREZDJCendQbXY6SkJlTzNjLV9TRENyQk1RdnFKZGRQdw==';

const TJ_BY_CODE = {
  '01': { alias: 'tjac', label: 'TJAC' },
  '02': { alias: 'tjal', label: 'TJAL' },
  '03': { alias: 'tjap', label: 'TJAP' },
  '04': { alias: 'tjam', label: 'TJAM' },
  '05': { alias: 'tjba', label: 'TJBA' },
  '06': { alias: 'tjce', label: 'TJCE' },
  '07': { alias: 'tjdft', label: 'TJDFT' },
  '08': { alias: 'tjes', label: 'TJES' },
  '09': { alias: 'tjgo', label: 'TJGO' },
  '10': { alias: 'tjma', label: 'TJMA' },
  '11': { alias: 'tjmt', label: 'TJMT' },
  '12': { alias: 'tjms', label: 'TJMS' },
  '13': { alias: 'tjmg', label: 'TJMG' },
  '14': { alias: 'tjpa', label: 'TJPA' },
  '15': { alias: 'tjpb', label: 'TJPB' },
  '16': { alias: 'tjpr', label: 'TJPR' },
  '17': { alias: 'tjpe', label: 'TJPE' },
  '18': { alias: 'tjpi', label: 'TJPI' },
  '19': { alias: 'tjrj', label: 'TJRJ' },
  '20': { alias: 'tjrn', label: 'TJRN' },
  '21': { alias: 'tjrs', label: 'TJRS' },
  '22': { alias: 'tjro', label: 'TJRO' },
  '23': { alias: 'tjrr', label: 'TJRR' },
  '24': { alias: 'tjsc', label: 'TJSC' },
  '25': { alias: 'tjse', label: 'TJSE' },
  '26': { alias: 'tjsp', label: 'TJSP' },
  '27': { alias: 'tjto', label: 'TJTO' },
};

function onlyDigits(value) {
  return String(value ?? '').replace(/\D/g, '');
}

function formatCnj(digits) {
  if (digits.length !== 20) return digits;
  return `${digits.slice(0, 7)}-${digits.slice(7, 9)}.${digits.slice(9, 13)}.${digits.slice(13, 14)}.${digits.slice(14, 16)}.${digits.slice(16, 20)}`;
}

function resolveTribunal(digits) {
  if (digits.length !== 20) return null;
  const segment = digits.slice(13, 14);
  const courtCode = digits.slice(14, 16);

  if (segment === '8') {
    const entry = TJ_BY_CODE[courtCode];
    return entry ? { alias: entry.alias, label: entry.label } : null;
  }
  if (segment === '4') {
    const number = Number(courtCode);
    if (number >= 1 && number <= 6) return { alias: `trf${number}`, label: `TRF${number}` };
    return null;
  }
  if (segment === '5') {
    if (courtCode === '00') return { alias: 'tst', label: 'TST' };
    const number = Number(courtCode);
    if (number >= 1 && number <= 24) return { alias: `trt${number}`, label: `TRT${number}` };
    return null;
  }
  if (segment === '3') return { alias: 'stj', label: 'STJ' };
  if (segment === '1') return { alias: 'stf', label: 'STF' };
  if (segment === '6') return { alias: 'tse', label: 'TSE' };
  if (segment === '7') return { alias: 'stm', label: 'STM' };
  return null;
}

function normalizeAlias(input) {
  const clean = String(input || '').trim().toLowerCase().replace(/[^a-z0-9_]/g, '');
  if (!clean) return null;
  if (clean.startsWith('api_publica_')) return clean;
  return `api_publica_${clean}`;
}

export default async function (req) {
  try {
    const base44 = createClientFromRequest(req);
    const user = await base44.auth.me().catch((error) => (error.status === 401 ? null : Promise.reject(error)));
    if (!user) return Response.json({ error: 'Não autenticado.' }, { status: 401 });

    const body = await req.json().catch(() => ({}));
    const digits = onlyDigits(body.cnjNumber).slice(0, 20);
    if (digits.length !== 20) {
      return Response.json({ error: 'Informe o número CNJ completo, com 20 dígitos.' }, { status: 400 });
    }

    const auto = resolveTribunal(digits);
    const manualAlias = normalizeAlias(body.alias);
    const alias = manualAlias || auto?.alias;
    if (!alias) {
      return Response.json({
        error: 'Não foi possível identificar o tribunal pelo número CNJ. Selecione o tribunal manualmente.',
        needsAlias: true,
      }, { status: 422 });
    }

    let apiKey = null;
    const companyId = user.data?.company_id || user.company_id || '';
    if (companyId) {
      const settings = await base44.asServiceRole.entities.IntegrationSetting
        .filter({ company_id: companyId })
        .catch(() => []);
      apiKey = settings?.[0]?.datajud_api_key || null;
    }
    if (!apiKey) apiKey = DEFAULT_KEY;

    let response;
    try {
      response = await fetch(`${DATAJUD_BASE}/${alias}/_search`, {
        method: 'POST',
        headers: {
          'Content-Type': 'application/json',
          Accept: 'application/json',
          'User-Agent': 'Mozilla/5.0 (compatible; JurisVault/1.0)',
          Authorization: `APIKey ${apiKey}`,
        },
        body: JSON.stringify({ size: 1, query: { match: { numeroProcesso: digits } } }),
        signal: AbortSignal.timeout(TIMEOUT_MS),
      });
    } catch (networkError) {
      const timedOut = networkError?.name === 'TimeoutError' || networkError?.name === 'AbortError';
      return Response.json({
        error: timedOut
          ? 'O DataJud/CNJ não respondeu em 15 segundos. Tente novamente em instantes.'
          : 'Não foi possível alcançar o DataJud/CNJ. Verifique a conexão e tente novamente.',
      }, { status: 504 });
    }

    if (response.status === 401) {
      return Response.json({
        error: 'O DataJud recusou a chave de API. Peça ao administrador para atualizar a chave do DataJud em Ajustes.',
      }, { status: 502 });
    }
    if (response.status === 403) {
      return Response.json({
        error: 'O DataJud/CNJ bloqueou o acesso a partir deste servidor (restrição de origem do CNJ). Tente novamente mais tarde.',
      }, { status: 502 });
    }
    if (response.status === 404) {
      return Response.json({
        error: `O tribunal ${auto?.label || alias} não está disponível no DataJud público.`,
      }, { status: 404 });
    }
    if (!response.ok) {
      return Response.json({
        error: `O DataJud/CNJ está temporariamente instável (HTTP ${response.status}). Tente novamente em instantes.`,
      }, { status: 502 });
    }

    const payload = await response.json().catch(() => null);
    const hit = payload?.hits?.hits?.[0]?._source;
    if (!hit) {
      return Response.json({
        found: false,
        alias,
        tribunal: auto?.label || alias,
        error: 'Processo não localizado no DataJud para este tribunal. Confira o número e o tribunal selecionado.',
      }, { status: 200 });
    }

    const movements = Array.isArray(hit.movimentos) ? hit.movimentos : [];
    const normalizedMovements = movements
      .map((movement) => {
        const date = movement.dataHora || movement.data_hora || null;
        const complements = Array.isArray(movement.complementosTabelados)
          ? movement.complementosTabelados
            .map((item) => item?.descricao || item?.valor || '')
            .filter(Boolean)
            .join(' · ')
          : '';
        return {
          code: String(movement.codigo ?? movement.code ?? ''),
          name: movement.nome || movement.name || 'Movimento',
          date,
          complements,
          hash: `${movement.codigo ?? ''}-${date ?? ''}-${(movement.nome || '').slice(0, 40)}`,
        };
      })
      .filter((movement) => !!movement.date)
      .sort((a, b) => new Date(b.date) - new Date(a.date))
      .slice(0, 400);

    return Response.json({
      found: true,
      alias,
      tribunal: hit.tribunal || auto?.label || alias,
      numero_processo: formatCnj(digits),
      classe: hit.classe?.nome || null,
      orgao_julgador: hit.orgaoJulgador?.nome || null,
      assuntos: Array.isArray(hit.assuntos) ? hit.assuntos.map((item) => item?.nome).filter(Boolean) : [],
      data_ajuizamento: hit.dataAjuizamento || null,
      grau: hit.grau || null,
      last_update: hit.dataHoraUltimaAtualizacao || null,
      movements: normalizedMovements,
    });
  } catch (error) {
    return Response.json({ error: error.message || 'Erro inesperado ao consultar o DataJud.' }, { status: 500 });
  }
}
