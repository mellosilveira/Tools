import { createClientFromRequest } from 'npm:@base44/sdk@0.8.54';

const TIMEOUT_MS = 10000;

function onlyDigits(value) {
  return String(value ?? '').replace(/\D/g, '');
}

const REGISTRATION_STATUS = {
  1: 'Nula',
  2: 'Ativa',
  3: 'Suspensa',
  4: 'Inapta',
  8: 'Baixada',
};

export default async function (req) {
  try {
    const base44 = createClientFromRequest(req);
    const user = await base44.auth.me().catch((error) => (error.status === 401 ? null : Promise.reject(error)));
    if (!user) return Response.json({ error: 'Não autenticado.' }, { status: 401 });

    const body = await req.json().catch(() => ({}));
    const action = String(body.action || '').trim();

    let url = null;
    if (action === 'cnpj') {
      const cnpj = onlyDigits(body.cnpj);
      if (cnpj.length !== 14) return Response.json({ error: 'Informe um CNPJ com 14 dígitos.' }, { status: 400 });
      url = `https://brasilapi.com.br/api/cnpj/v1/${cnpj}`;
    } else if (action === 'cep') {
      const cep = onlyDigits(body.cep);
      if (cep.length !== 8) return Response.json({ error: 'Informe um CEP com 8 dígitos.' }, { status: 400 });
      url = `https://brasilapi.com.br/api/cep/v2/${cep}`;
    } else if (action === 'feriados') {
      const ano = Number(body.ano);
      if (!Number.isInteger(ano) || ano < 1900 || ano > 2100) {
        return Response.json({ error: 'Informe um ano válido para os feriados.' }, { status: 400 });
      }
      url = `https://brasilapi.com.br/api/feriados/v1/${ano}`;
    } else {
      return Response.json({ error: 'Ação inválida. Use cnpj, cep ou feriados.' }, { status: 400 });
    }

    let response;
    try {
      response = await fetch(url, {
        headers: { Accept: 'application/json' },
        signal: AbortSignal.timeout(TIMEOUT_MS),
      });
    } catch (networkError) {
      const timedOut = networkError?.name === 'TimeoutError' || networkError?.name === 'AbortError';
      return Response.json({
        error: timedOut
          ? 'A BrasilAPI não respondeu em 10 segundos. Tente novamente em instantes.'
          : 'Não foi possível alcançar a BrasilAPI. Tente novamente em instantes.',
      }, { status: 504 });
    }

    if (response.status === 404) {
      const message = action === 'cnpj'
        ? 'CNPJ não encontrado na Receita Federal.'
        : action === 'cep'
          ? 'CEP não encontrado.'
          : 'Feriados não encontrados para o ano informado.';
      return Response.json({ error: message }, { status: 404 });
    }
    if (!response.ok) {
      return Response.json({
        error: `A BrasilAPI está temporariamente instável (HTTP ${response.status}). Tente novamente em instantes.`,
      }, { status: 502 });
    }

    const payload = await response.json().catch(() => null);
    if (!payload) {
      return Response.json({ error: 'A BrasilAPI retornou uma resposta inesperada.' }, { status: 502 });
    }

    if (action === 'cnpj') {
      const partners = Array.isArray(payload.qsa)
        ? payload.qsa.map((item) => `${item.nome_socio}${item.qualificacao_socio ? ` (${item.qualificacao_socio})` : ''}`)
        : [];
      return Response.json({
        cnpj: payload.cnpj,
        razao_social: payload.razao_social || '',
        nome_fantasia: payload.nome_fantasia || '',
        situacao_cadastral: REGISTRATION_STATUS[payload.situacao_cadastral] || payload.descricao_situacao_cadastral || '',
        email: payload.email || '',
        phone: payload.ddd_telefone_1 || '',
        zip_code: payload.cep || '',
        street: payload.logradouro || '',
        address_number: [payload.numero, payload.complemento].filter(Boolean).join(' - '),
        neighborhood: payload.bairro || '',
        city: payload.municipio || '',
        state: payload.uf || '',
        partners,
      });
    }

    if (action === 'cep') {
      return Response.json({
        zip_code: payload.cep || '',
        street: payload.street || '',
        neighborhood: payload.neighborhood || '',
        city: payload.city || '',
        state: payload.state || '',
      });
    }

    const holidays = Array.isArray(payload)
      ? payload.map((item) => ({ date: item.date, name: item.name }))
      : [];
    return Response.json({ holidays });
  } catch (error) {
    return Response.json({ error: error.message || 'Erro inesperado ao consultar a BrasilAPI.' }, { status: 500 });
  }
}
