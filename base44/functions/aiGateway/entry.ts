import { createClientFromRequest } from 'npm:@base44/sdk@0.8.54';

const LEVELS = ['público', 'interno', 'confidencial', 'restrito'];
const MANAGER_ROLES = ['admin', 'admin_profissional'];
const AI_ROLES = ['admin', 'admin_profissional', 'gerente', 'profissional', 'leitura_profissional'];
const TIMEOUT_MS = 45000;

const PROVIDER_KIND = {
  openai: 'openai',
  groq: 'openai',
  openrouter: 'openai',
  custom_openai_compatible: 'openai',
  gemini: 'gemini',
  anthropic: 'anthropic',
};

const BASE_URLS = {
  openai: 'https://api.openai.com/v1',
  groq: 'https://api.groq.com/openai/v1',
  openrouter: 'https://openrouter.ai/api/v1',
};

const json = (body, status = 200) => Response.json(body, { status });
const levelIndex = (level) => {
  const index = LEVELS.indexOf(level);
  return index === -1 ? 1 : index;
};
const clean = (value) => String(value ?? '').replace(/\s+/g, ' ').trim();

function companyOf(user, fallback) {
  return String(user?.company_id || user?.data?.company_id || fallback || '');
}

function maskPii(text) {
  let output = String(text ?? '');
  const counters = { CPF: 0, CNPJ: 0, EMAIL: 0 };

  output = output.replace(/\b\d{2}\.\d{3}\.\d{3}\/\d{4}-\d{2}\b|\b\d{14}\b/g, (match) => {
    counters.CNPJ += 1;
    return `[CNPJ_${counters.CNPJ}]`;
  });
  output = output.replace(/\b\d{3}\.\d{3}\.\d{3}-\d{2}\b|\b\d{11}\b/g, (match) => {
    counters.CPF += 1;
    return `[CPF_${counters.CPF}]`;
  });
  output = output.replace(/[\w.+-]+@[\w-]+\.[\w.-]+/g, (match) => {
    counters.EMAIL += 1;
    return `[EMAIL_${counters.EMAIL}]`;
  });

  return output;
}

function parseJsonLoose(text) {
  if (!text) return null;
  const stripped = String(text).trim().replace(/^```(?:json)?/i, '').replace(/```$/, '').trim();
  const start = stripped.indexOf('{');
  const end = stripped.lastIndexOf('}');
  if (start === -1 || end === -1 || end <= start) return null;
  try {
    return JSON.parse(stripped.slice(start, end + 1));
  } catch {
    return null;
  }
}

function providerError(status, raw) {
  if (status === 401 || status === 403) return 'A chave de API foi recusada pelo provedor. Confira a chave e as permissões.';
  if (status === 429) return 'Limite de uso do provedor atingido. Tente novamente em instantes ou troque de provedor.';
  if (status === 404) return 'Modelo não encontrado no provedor. Confira o nome do modelo.';
  if (status === 400) return `O provedor recusou a requisição (400)${clean(raw) ? `: ${clean(raw).slice(0, 180)}` : ''}`;
  return `O provedor respondeu com erro ${status}${clean(raw) ? `: ${clean(raw).slice(0, 180)}` : ''}`;
}

async function requestWithTimeout(url, options) {
  const controller = new AbortController();
  const timer = setTimeout(() => controller.abort(), TIMEOUT_MS);
  try {
    return await fetch(url, { ...options, signal: controller.signal });
  } finally {
    clearTimeout(timer);
  }
}

async function callProvider(config, system, userPrompt) {
  const kind = PROVIDER_KIND[config.provider];
  const apiKey = config.api_key_encrypted;
  const model = config.model_name;

  if (kind === 'gemini') {
    const url = `https://generativelanguage.googleapis.com/v1beta/models/${encodeURIComponent(model)}:generateContent?key=${encodeURIComponent(apiKey)}`;
    const response = await requestWithTimeout(url, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({
        contents: [{ role: 'user', parts: [{ text: `${system}\n\n${userPrompt}` }] }],
        generationConfig: { temperature: 0.2, maxOutputTokens: 1600 },
      }),
    });
    const raw = await response.text();
    if (!response.ok) throw new Error(providerError(response.status, raw));
    const payload = JSON.parse(raw);
    const text = (payload?.candidates?.[0]?.content?.parts || []).map((part) => part.text || '').join('');
    return text;
  }

  if (kind === 'anthropic') {
    const response = await requestWithTimeout('https://api.anthropic.com/v1/messages', {
      method: 'POST',
      headers: {
        'Content-Type': 'application/json',
        'x-api-key': apiKey,
        'anthropic-version': '2023-06-01',
      },
      body: JSON.stringify({
        model,
        max_tokens: 1600,
        temperature: 0.2,
        system,
        messages: [{ role: 'user', content: userPrompt }],
      }),
    });
    const raw = await response.text();
    if (!response.ok) throw new Error(providerError(response.status, raw));
    const payload = JSON.parse(raw);
    return (payload?.content || []).map((part) => part.text || '').join('');
  }

  const base = config.provider === 'custom_openai_compatible'
    ? String(config.custom_base_url || '').replace(/\/+$/, '')
    : BASE_URLS[config.provider];
  const url = `${base}/chat/completions`;
  const headers = {
    'Content-Type': 'application/json',
    Authorization: `Bearer ${apiKey}`,
  };
  if (config.provider === 'openrouter') {
    headers['HTTP-Referer'] = 'https://secure-legal-base.base44.app';
    headers['X-Title'] = 'JurisVault';
  }

  const response = await requestWithTimeout(url, {
    method: 'POST',
    headers,
    body: JSON.stringify({
      model,
      temperature: 0.2,
      max_tokens: 1600,
      messages: [
        { role: 'system', content: system },
        { role: 'user', content: userPrompt },
      ],
    }),
  });
  const raw = await response.text();
  if (!response.ok) throw new Error(providerError(response.status, raw));
  const payload = JSON.parse(raw);
  return payload?.choices?.[0]?.message?.content || '';
}

function summarizeConfig(record) {
  if (!record) {
    return {
      configured: false,
      provider: '',
      model_name: '',
      custom_base_url: '',
      max_allowed_confidentiality: 'confidencial',
      mask_pii_before_send: true,
      active: false,
      api_key_last4: '',
    };
  }
  return {
    configured: Boolean(record.active && record.api_key_encrypted),
    provider: record.provider || '',
    model_name: record.model_name || '',
    custom_base_url: record.custom_base_url || '',
    max_allowed_confidentiality: record.max_allowed_confidentiality || 'confidencial',
    mask_pii_before_send: record.mask_pii_before_send !== false,
    active: record.active !== false,
    api_key_last4: record.api_key_last4 || '',
  };
}

async function loadConfig(base44, companyId) {
  const rows = await base44.asServiceRole.entities.AiProviderConfig.filter({ company_id: companyId });
  return rows[0] || null;
}

async function loadResource(base44, task, resourceId) {
  if (!resourceId) return { error: 'Recurso não informado.', status: 400 };

  if (task === 'publication_analysis') {
    const rows = await base44.entities.OfficialPublication.filter({ id: resourceId });
    const publication = rows[0];
    if (!publication) return { error: 'Publicação não encontrada ou sem permissão de acesso.', status: 404 };

    let level = 'interno';
    if (publication.case_id) {
      const cases = await base44.entities.LegalCase.filter({ id: publication.case_id });
      if (cases[0]?.confidentiality_level) level = cases[0].confidentiality_level;
    }

    return {
      level,
      title: `${publication.communication_type || 'Publicação'}${publication.cnj_number ? ` — ${publication.cnj_number}` : ''}`,
      prompt: [
        `Tribunal: ${publication.court_acronym || 'não informado'}`,
        `Data de disponibilização: ${publication.available_date || 'não informada'}`,
        `Tipo de comunicação: ${publication.communication_type || 'não informado'}`,
        `Processo: ${publication.cnj_number || 'não informado'}`,
        '',
        'Teor da publicação:',
        String(publication.content_text || '').slice(0, 8000),
      ].join('\n'),
    };
  }

  if (task === 'movements_explain') {
    const cases = await base44.entities.LegalCase.filter({ id: resourceId });
    const legalCase = cases[0];
    if (!legalCase) return { error: 'Processo não encontrado ou sem permissão de acesso.', status: 404 };

    const movements = await base44.entities.CaseMovement.filter({ case_id: legalCase.id }, '-movement_date', 12);
    if (!movements.length) {
      return { error: 'Este processo ainda não possui andamentos registrados para explicar.', status: 400 };
    }

    const timeline = movements
      .map((movement) => {
        const when = movement.movement_date ? String(movement.movement_date).slice(0, 10) : 'data não informada';
        return `- ${when}: ${movement.movement_name}${movement.complements_text ? ` (${movement.complements_text})` : ''}`;
      })
      .join('\n');

    return {
      level: legalCase.confidentiality_level || 'interno',
      title: legalCase.title || 'Andamentos do processo',
      prompt: [
        `Processo: ${legalCase.title}`,
        `Cliente: ${legalCase.client_name || 'não informado'}`,
        `Área: ${legalCase.practice_area || 'não informada'}`,
        `Tribunal: ${legalCase.court_or_organ || 'não informado'}`,
        '',
        'Andamentos mais recentes:',
        timeline,
      ].join('\n'),
    };
  }

  if (task === 'document_summary') {
    const rows = await base44.entities.Document.filter({ id: resourceId });
    const document = rows[0];
    if (!document) return { error: 'Documento não encontrado ou sem permissão de acesso.', status: 404 };

    const commentRows = await base44.entities.DocumentComment
      .filter({ document_id: document.id })
      .catch(() => []);
    const comments = (Array.isArray(commentRows) ? commentRows : [])
      .sort((a, b) => String(b.created_date || '').localeCompare(String(a.created_date || '')))
      .slice(0, 8)
      .map((comment) => `- ${comment.user_name || 'Equipe'}: ${comment.text}`)
      .join('\n');

    return {
      level: document.confidentiality || 'interno',
      title: document.title || 'Documento',
      prompt: [
        `Título: ${document.title}`,
        `Categoria: ${document.category || 'não informada'}`,
        `Status: ${document.status || 'não informado'}`,
        `Cliente: ${document.client_name || 'não informado'}`,
        `Processo: ${document.case_number || 'não informado'}`,
        `Responsável: ${document.responsible || 'não informado'}`,
        `Validade: ${document.expiry_date || 'não informada'}`,
        `Arquivo: ${document.file_name || 'não informado'}`,
        `Tags: ${(document.tags || []).join(', ') || 'nenhuma'}`,
        '',
        'Descrição/teor disponível:',
        String(document.description || 'sem descrição cadastrada').slice(0, 6000),
        '',
        'Comentários internos:',
        comments || 'nenhum',
      ].join('\n'),
    };
  }

  return { error: 'Tarefa de IA não suportada.', status: 400 };
}

function buildPrompt(task, resource) {
  if (task === 'publication_analysis') {
    return {
      system: 'Você é assistente jurídico de um escritório de advocacia brasileiro. Analise a comunicação oficial publicada pelo tribunal e responda SOMENTE com JSON válido, sem markdown, no formato exato: {"summary_points":["ponto 1","ponto 2","ponto 3"],"act_type":"sentença|despacho|audiência|prazo|outro","suggested_days":15,"counting_rule":"dias_uteis_cpc|dias_uteis_clt|dias_corridos|data_fixa","next_step":"próximo passo recomendado"}. Se não houver prazo identificável, use suggested_days 0. Não invente informações ausentes.',
      user: resource.prompt,
    };
  }

  if (task === 'movements_explain') {
    return {
      system: 'Você explica andamentos processuais para clientes leigos de um escritório de advocacia brasileiro. Escreva em português do Brasil, tom respeitoso e acolhedor, sem juridiquês, com no máximo 900 caracteres, pronto para envio por WhatsApp. Comece com "Olá!" e finalize dizendo que o escritório segue acompanhando o caso. Não invente prazos, decisões ou valores que não estejam no texto.',
      user: resource.prompt,
    };
  }

  if (task === 'simplify_text') {
    return {
      system: 'Você reescreve mensagens de um escritório de advocacia brasileiro para clientes leigos. Preserve TODOS os fatos, datas, valores, nomes de documentos e pedidos do texto original, mas use linguagem simples, acolhedora e direta, sem juridiquês. Máximo de 700 caracteres. Responda apenas com a mensagem final, sem explicações, sem aspas e sem markdown.',
      user: resource.prompt,
    };
  }

  if (task === 'minuta_review') {
    return {
      system: 'Você é revisor jurídico sênior de um escritório de advocacia brasileiro. Analise a minuta ou contrato fornecido e responda SOMENTE com JSON válido, sem markdown, no formato exato: {"risks":["risco jurídico 1","risco jurídico 2"],"missing_clauses":["cláusula ausente 1"],"suggestions":["sugestão objetiva de melhoria 1"]}. Considere a legislação brasileira (Código Civil, CPC, CDC, Lei 8.906/94, LGPD quando aplicável). Use apenas o que estiver no texto, sem inventar fatos, partes ou valores. Máximo de 5 itens por lista.',
      user: resource.prompt,
    };
  }

  if (task === 'minuta_rewrite') {
    return {
      system: 'Você revisa a redação de minutas e contratos de um escritório de advocacia brasileiro. Reescreva o texto com português jurídico claro, coeso e formal, preservando INTEGRALMENTE todas as partes, nomes, datas, valores, cláusulas e condições do original. Não inclua comentários, avisos, títulos novos ou explicações. Responda apenas com o texto final da minuta, mantendo quebras de linha e a estrutura original.',
      user: resource.prompt,
    };
  }

  return {
    system: 'Você analisa documentos jurídicos de um escritório brasileiro. Responda SOMENTE com JSON válido, sem markdown, no formato exato: {"executive_summary":"resumo executivo em até 5 linhas","dates":["datas ou prazos citados"],"attention_points":["ponto de atenção 1","ponto de atenção 2"]}. Use apenas o que estiver no conteúdo fornecido.',
    user: resource.prompt,
  };
}

export default async function (req) {
  const base44 = createClientFromRequest(req);

  let user = null;
  try {
    user = await base44.auth.me();
  } catch (error) {
    if (error?.status !== 401) throw error;
  }
  if (!user) return json({ ok: false, code: 'unauthorized', error: 'Não autenticado.' }, 401);

  let body = {};
  try {
    body = await req.json();
  } catch {
    body = {};
  }

  const task = String(body.task_type || '');
  const companyId = companyOf(user, body.company_id);
  const role = user.role || '';
  const isManager = MANAGER_ROLES.includes(role);

  if (task === 'config') {
    const record = await loadConfig(base44, companyId);
    return json({ ok: true, ...summarizeConfig(record) });
  }

  if (task === 'save') {
    if (!isManager) {
      return json({ ok: false, code: 'forbidden', error: 'Apenas administradores do escritório podem alterar a configuração de IA.' }, 403);
    }

    const payload = body.config || {};
    const provider = String(payload.provider || '');
    const modelName = clean(payload.model_name);
    const customBaseUrl = clean(payload.custom_base_url);
    const apiKey = String(payload.api_key || '').trim();

    if (!PROVIDER_KIND[provider]) return json({ ok: false, code: 'invalid', error: 'Selecione um provedor válido.' }, 400);
    if (!modelName) return json({ ok: false, code: 'invalid', error: 'Informe o nome do modelo.' }, 400);
    if (provider === 'custom_openai_compatible' && !customBaseUrl) {
      return json({ ok: false, code: 'invalid', error: 'Informe a URL base do servidor compatível com OpenAI.' }, 400);
    }

    const existing = await loadConfig(base44, companyId);
    if (!apiKey && !existing?.api_key_encrypted) {
      return json({ ok: false, code: 'invalid', error: 'Informe a chave de API do provedor.' }, 400);
    }

    const record = {
      company_id: companyId,
      provider,
      model_name: modelName,
      custom_base_url: provider === 'custom_openai_compatible' ? customBaseUrl : '',
      max_allowed_confidentiality: LEVELS.includes(payload.max_allowed_confidentiality)
        ? payload.max_allowed_confidentiality
        : 'confidencial',
      mask_pii_before_send: payload.mask_pii_before_send !== false,
      active: payload.active !== false,
      updated_at: new Date().toISOString(),
      updated_by_name: user.full_name || user.email || '',
    };
    if (apiKey) {
      record.api_key_encrypted = apiKey;
      record.api_key_last4 = apiKey.slice(-4);
    }

    const saved = existing
      ? await base44.asServiceRole.entities.AiProviderConfig.update(existing.id, record)
      : await base44.asServiceRole.entities.AiProviderConfig.create(record);

    return json({ ok: true, ...summarizeConfig(saved) });
  }

  if (task === 'test') {
    if (!isManager) {
      return json({ ok: false, code: 'forbidden', error: 'Apenas administradores do escritório podem testar a conexão.' }, 403);
    }
    const record = await loadConfig(base44, companyId);
    if (!record?.api_key_encrypted || !record.active) {
      return json({ ok: false, code: 'not_configured', error: 'Nenhum provedor de IA ativo foi configurado ainda.' }, 200);
    }

    const started = Date.now();
    try {
      const text = await callProvider(record, 'Responda apenas com a palavra OK.', 'Teste de conexão.');
      return json({
        ok: true,
        provider: record.provider,
        model_name: record.model_name,
        latency_ms: Date.now() - started,
        reply: clean(text).slice(0, 120),
      });
    } catch (error) {
      const message = error?.name === 'AbortError'
        ? 'O provedor demorou mais de 45 segundos para responder.'
        : (error?.message || 'Não foi possível conectar ao provedor.');
      return json({ ok: false, code: 'provider_error', error: message }, 200);
    }
  }

  if (task === 'question_search') {
    if (!AI_ROLES.includes(role)) {
      return json({ ok: false, code: 'forbidden', error: 'Seu perfil não tem acesso às ferramentas de IA.' }, 403);
    }
    const query = clean(body.query).slice(0, 300);
    if (!query) return json({ ok: false, code: 'invalid', error: 'Digite o tema da busca.' }, 400);

    const config = await loadConfig(base44, companyId);
    if (!config?.api_key_encrypted || !config.active) {
      return json({ ok: false, code: 'not_configured', error: 'Nenhum provedor de IA ativo foi configurado para este escritório.' }, 200);
    }

    const system = 'Você é especialista em direito e concursos públicos brasileiros. A partir do tema buscado, liste termos relacionados, sinônimos e conceitos jurídicos que apareceriam em questões sobre o assunto. Responda SOMENTE com JSON válido, sem markdown, no formato exato: {"terms":["termo 1","termo 2"]}. Máximo de 15 termos, em português, sem repetições.';
    try {
      const text = await callProvider(config, system, `Tema buscado: ${query}`);
      const data = parseJsonLoose(text);
      const terms = Array.isArray(data?.terms)
        ? data.terms.filter((item) => typeof item === 'string' && clean(item)).map((item) => clean(item)).slice(0, 15)
        : [];
      return json({
        ok: true,
        terms: terms.length ? terms : [query],
        provider: config.provider,
        model_name: config.model_name,
      });
    } catch (error) {
      const message = error?.name === 'AbortError'
        ? 'O provedor de IA demorou mais de 45 segundos para responder.'
        : (error?.message || 'Não foi possível consultar o provedor de IA.');
      return json({ ok: false, code: 'provider_error', error: message }, 200);
    }
  }

  if (!['publication_analysis', 'movements_explain', 'document_summary', 'simplify_text', 'minuta_review', 'minuta_rewrite'].includes(task)) {
    return json({ ok: false, code: 'invalid', error: 'Tarefa de IA não suportada.' }, 400);
  }

  if (!AI_ROLES.includes(role)) {
    return json({ ok: false, code: 'forbidden', error: 'Seu perfil não tem acesso às ferramentas de IA.' }, 403);
  }

  const config = await loadConfig(base44, companyId);
  if (!config?.api_key_encrypted || !config.active) {
    return json({
      ok: false,
      code: 'not_configured',
      error: 'Nenhum provedor de IA ativo foi configurado para este escritório.',
    }, 200);
  }

  let resource;
  if (task === 'simplify_text') {
    const draft = String(body.text || '').trim().slice(0, 4000);
    if (!draft) return json({ ok: false, code: 'invalid', error: 'Escreva a mensagem antes de pedir a simplificação.' }, 400);
    resource = { level: 'interno', title: 'Mensagem para o cliente', prompt: draft };
  } else if (task === 'minuta_review' || task === 'minuta_rewrite') {
    const draft = String(body.content || '').trim().slice(0, 14000);
    if (!draft) return json({ ok: false, code: 'invalid', error: 'Gere ou escreva o texto da minuta antes de usar a IA.' }, 400);
    resource = {
      level: LEVELS.includes(body.confidentiality_level) ? body.confidentiality_level : 'interno',
      title: clean(body.title) || 'Minuta / contrato',
      prompt: draft,
    };
  } else {
    resource = await loadResource(base44, task, body.resource_id);
  }
  if (resource.error) return json({ ok: false, code: 'resource_error', error: resource.error }, resource.status || 400);

  const maxLevel = config.max_allowed_confidentiality || 'confidencial';
  if (levelIndex(resource.level) > levelIndex(maxLevel)) {
    return json({
      ok: false,
      code: 'confidentiality_blocked',
      error: `Este conteúdo é classificado como "${resource.level}" e a política do escritório permite enviar à IA externa apenas até o nível "${maxLevel}". Ajuste em Configurações → Inteligência Artificial ou trate o conteúdo internamente.`,
    }, 200);
  }

  const { system, user: userPrompt } = buildPrompt(task, resource);
  const safePrompt = config.mask_pii_before_send !== false ? maskPii(userPrompt) : userPrompt;
  const started = Date.now();

  let text = '';
  try {
    text = await callProvider(config, system, safePrompt);
  } catch (error) {
    const message = error?.name === 'AbortError'
      ? 'O provedor de IA demorou mais de 45 segundos para responder. Tente novamente.'
      : (error?.message || 'Não foi possível consultar o provedor de IA.');
    return json({ ok: false, code: 'provider_error', error: message }, 200);
  }

  const latency = Date.now() - started;
  const data = parseJsonLoose(text);

  try {
    await base44.asServiceRole.entities.AuditLog.create({
      action: 'uso_ia',
      document_id: String(body.resource_id || ''),
      document_title: `IA (${task}) — ${resource.title}`.slice(0, 180),
      document_confidentiality: resource.level,
      user_id: user.id,
      user_name: user.full_name || '',
      user_email: user.email || '',
      company_id: companyId,
    });
  } catch {
    // auditoria nunca deve bloquear a resposta ao usuário
  }

  return json({
    ok: true,
    text: String(text || '').trim(),
    data,
    provider: config.provider,
    model_name: config.model_name,
    latency_ms: latency,
    masked: config.mask_pii_before_send !== false,
  });
}
