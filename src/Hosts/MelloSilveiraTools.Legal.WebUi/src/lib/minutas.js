import { apiClient } from '@/api/entityClient';

export const TEMPLATE_CATEGORIES = [
  { value: 'procuracao', label: 'Procuração' },
  { value: 'contrato_honorarios', label: 'Contrato de honorários' },
  { value: 'hipossuficiencia', label: 'Declaração de hipossuficiência' },
  { value: 'peticao_inicial', label: 'Petição inicial' },
  { value: 'contestacao', label: 'Contestação' },
  { value: 'contrato_empresarial', label: 'Contrato empresarial' },
  { value: 'notificacao_extrajudicial', label: 'Notificação extrajudicial' },
  { value: 'parecer', label: 'Parecer' },
  { value: 'outro', label: 'Outro' },
];

export const DOC_TYPES = [
  { value: 'procuracao', label: 'Procuração' },
  { value: 'contrato_honorarios', label: 'Contrato de honorários' },
  { value: 'contrato_cliente', label: 'Contrato com cliente' },
  { value: 'minuta_processual', label: 'Minuta processual' },
  { value: 'notificacao', label: 'Notificação' },
  { value: 'outro', label: 'Outro' },
];

export const LIFECYCLE = {
  rascunho: { label: 'Rascunho', className: 'bg-muted text-muted-foreground border-border' },
  em_revisao: { label: 'Em revisão', className: 'bg-amber-100 text-amber-700 border-amber-200' },
  aguardando_assinatura: { label: 'Aguardando assinatura', className: 'bg-blue-100 text-blue-700 border-blue-200' },
  assinado_vigente: { label: 'Assinado / Vigente', className: 'bg-emerald-100 text-emerald-700 border-emerald-200' },
  encerrado: { label: 'Encerrado', className: 'bg-slate-200 text-slate-600 border-slate-300' },
};

export const LIFECYCLE_ORDER = ['rascunho', 'em_revisao', 'aguardando_assinatura', 'assinado_vigente', 'encerrado'];

export const SIGNATURE_METHODS = [
  { value: 'govbr_gratuito', label: 'GOV.BR — gratuito' },
  { value: 'icp_brasil', label: 'ICP-Brasil' },
  { value: 'link_externo', label: 'Plataforma externa (link)' },
  { value: 'fisica', label: 'Assinatura física' },
];

export const READJUSTMENT_INDEXES = [
  { value: 'IPCA', label: 'IPCA (IBGE)', monetary: 'ipca' },
  { value: 'IGPM', label: 'IGP-M (FGV)', monetary: 'igpm' },
  { value: 'SELIC', label: 'Selic (BCB)', monetary: 'selic' },
  { value: 'nenhum', label: 'Sem reajuste', monetary: '' },
];

export const CONFIDENTIALITY_LEVELS = ['público', 'interno', 'confidencial', 'restrito'];

export const GOVBR_ASSINADOR_URL = 'https://assinador.iti.br';

export const TEMPLATE_VARIABLES = [
  { token: '{{cliente.nome}}', label: 'Cliente — nome' },
  { token: '{{cliente.documento}}', label: 'Cliente — CPF/CNPJ' },
  { token: '{{cliente.email}}', label: 'Cliente — e-mail' },
  { token: '{{cliente.telefone}}', label: 'Cliente — telefone' },
  { token: '{{cliente.endereco}}', label: 'Cliente — endereço' },
  { token: '{{processo.cnj}}', label: 'Processo — nº CNJ' },
  { token: '{{processo.titulo}}', label: 'Processo — título' },
  { token: '{{processo.tribunal}}', label: 'Processo — tribunal' },
  { token: '{{processo.parte_contraria}}', label: 'Processo — parte contrária' },
  { token: '{{processo.valor_causa}}', label: 'Processo — valor da causa' },
  { token: '{{data.hoje}}', label: 'Data de hoje' },
  { token: '{{escritorio.nome}}', label: 'Escritório — nome' },
];

const formatMoney = (value) => Number(value || 0).toLocaleString('pt-BR', { style: 'currency', currency: 'BRL' });

const todayBR = () => new Date().toLocaleDateString('pt-BR', { day: '2-digit', month: 'long', year: 'numeric' });

const addressOf = (client) => {
  if (!client) return '';
  const parts = [
    client.street,
    client.address_number,
    client.neighborhood,
    client.city,
    client.state,
    client.zip_code,
  ].filter(Boolean);
  return parts.join(', ');
};

export const buildVariableContext = ({ client, legalCase, companyName }) => ({
  'cliente.nome': client?.name || '',
  'cliente.documento': client?.document_number || '',
  'cliente.email': client?.email || '',
  'cliente.telefone': client?.phone || '',
  'cliente.endereco': addressOf(client),
  'processo.cnj': legalCase?.cnj_number || '',
  'processo.titulo': legalCase?.title || '',
  'processo.tribunal': legalCase?.court_or_organ || '',
  'processo.parte_contraria': legalCase?.opposing_party || '',
  'processo.valor_causa': legalCase?.case_value ? formatMoney(legalCase.case_value) : '',
  'data.hoje': todayBR(),
  'escritorio.nome': companyName || '',
});

export function renderTemplate(content, context = {}) {
  return String(content || '').replace(/\{\{\s*([\w.]+)\s*\}\}/g, (match, key) => {
    const value = context[key];
    return value === undefined || value === null || value === '' ? match : String(value);
  });
}

export function restoreMaskedValues(text, original) {
  const maps = { CNPJ: [], CPF: [], EMAIL: [] };
  let source = String(original || '');
  source = source.replace(/\b\d{2}\.\d{3}\.\d{3}\/\d{4}-\d{2}\b|\b\d{14}\b/g, (match) => {
    maps.CNPJ.push(match);
    return `[CNPJ_${maps.CNPJ.length}]`;
  });
  source = source.replace(/\b\d{3}\.\d{3}\.\d{3}-\d{2}\b|\b\d{11}\b/g, (match) => {
    maps.CPF.push(match);
    return `[CPF_${maps.CPF.length}]`;
  });
  source = source.replace(/[\w.+-]+@[\w-]+\.[\w.-]+/g, (match) => {
    maps.EMAIL.push(match);
    return `[EMAIL_${maps.EMAIL.length}]`;
  });

  let restored = String(text || '');
  Object.entries(maps).forEach(([kind, values]) => {
    values.forEach((value, index) => {
      restored = restored.split(`[${kind}_${index + 1}]`).join(value);
    });
  });
  return restored;
}

const escapeHtml = (value) => String(value ?? '')
  .replace(/&/g, '&amp;')
  .replace(/</g, '&lt;')
  .replace(/>/g, '&gt;');

const slugify = (value) => String(value || 'minuta')
  .normalize('NFD')
  .replace(/[\u0300-\u036f]/g, '')
  .replace(/[^\w]+/g, '-')
  .replace(/^-+|-+$/g, '')
  .toLowerCase()
  .slice(0, 70) || 'minuta';

export const paragraphsOf = (content) => String(content || '').split('\n');

export function downloadWordDoc({ title, content }) {
  const body = paragraphsOf(content)
    .map((line) => (line.trim() ? `<p>${escapeHtml(line)}</p>` : '<p>&nbsp;</p>'))
    .join('');
  const html = [
    '<html xmlns:o="urn:schemas-microsoft-com:office:office" xmlns:w="urn:schemas-microsoft-com:office:word" xmlns="http://www.w3.org/TR/REC-html40">',
    '<head><meta charset="utf-8">',
    `<title>${escapeHtml(title || 'Minuta')}</title>`,
    '<style>@page{size:A4;margin:3cm 2cm 2cm 3cm;}body{font-family:"Times New Roman",serif;font-size:12pt;line-height:1.5;}p{margin:0 0 8pt 0;text-align:justify;}</style>',
    '</head><body>',
    body,
    '</body></html>',
  ].join('');
  const blob = new Blob(['\ufeff', html], { type: 'application/msword' });
  const url = URL.createObjectURL(blob);
  const link = document.createElement('a');
  link.href = url;
  link.download = `${slugify(title)}.doc`;
  document.body.appendChild(link);
  link.click();
  link.remove();
  URL.revokeObjectURL(url);
}

export const DOCUMENT_CATEGORY_BY_TYPE = {
  procuracao: 'procuração',
  contrato_honorarios: 'contrato',
  contrato_cliente: 'contrato',
  minuta_processual: 'petição',
  notificacao: 'notificação',
  outro: 'outro',
};

export const contractDaysToExpire = (contract) => {
  if (!contract?.expiration_date) return null;
  const due = new Date(`${String(contract.expiration_date).slice(0, 10)}T12:00:00`);
  if (Number.isNaN(due.getTime())) return null;
  return Math.ceil((due.getTime() - Date.now()) / 86400000);
};

export const isExpiringSoon = (contract, days = 30) => {
  const remaining = contractDaysToExpire(contract);
  return remaining !== null && remaining >= 0 && remaining <= days;
};

export const SEED_TEMPLATES = [
  {
    title: 'Procuração Ad Judicia et Extra',
    category: 'procuracao',
    practice_area: 'Cível',
    content: `PROCURAÇÃO AD JUDICIA ET EXTRA

OUTORGANTE: {{cliente.nome}}, inscrito(a) no CPF/CNPJ sob o nº {{cliente.documento}}, com endereço em {{cliente.endereco}}, telefone {{cliente.telefone}} e e-mail {{cliente.email}}.

OUTORGADO: {{escritorio.nome}}, por seus advogados regularmente inscritos na Ordem dos Advogados do Brasil.

PODERES: Pelo presente instrumento particular de mandato, o(a) OUTORGANTE nomeia e constitui seu bastante procurador o(a) OUTORGADO(a), a quem confere os poderes da cláusula ad judicia et extra, para o foro em geral, podendo propor, contestar, reconvir, recorrer, desistir, transigir, firmar acordos, receber e dar quitação, substabelecer com ou sem reservas, bem como praticar todos os atos necessários ao fiel cumprimento deste mandato, em qualquer juízo, instância ou tribunal, inclusive perante órgãos administrativos.

PROCESSO VINCULADO: {{processo.titulo}} — nº {{processo.cnj}} ({{processo.tribunal}}).

{{data.hoje}}.


_______________________________________
{{cliente.nome}}`,
  },
  {
    title: 'Contrato de Honorários Advocatícios (Base)',
    category: 'contrato_honorarios',
    practice_area: 'Cível',
    content: `CONTRATO DE PRESTAÇÃO DE SERVIÇOS ADVOCATÍCIOS

CONTRATANTE: {{cliente.nome}}, inscrito(a) no CPF/CNPJ sob o nº {{cliente.documento}}, residente e domiciliado(a) em {{cliente.endereco}}, telefone {{cliente.telefone}}.

CONTRATADO: {{escritorio.nome}}.

CLÁUSULA 1ª — DO OBJETO
O presente contrato tem por objeto a prestação de serviços advocatícios referentes a {{processo.titulo}} — nº {{processo.cnj}}, em trâmite perante {{processo.tribunal}}, tendo como parte contrária {{processo.parte_contraria}}, valor da causa de {{processo.valor_causa}}.

CLÁUSULA 2ª — DOS HONORÁRIOS
Pelos serviços contratados, o CONTRATANTE pagará ao CONTRATADO honorários no valor de R$ ______________, na forma e nas condições ajustadas entre as partes.

CLÁUSULA 3ª — DAS DESPESAS
Correrão por conta do CONTRATANTE as custas processuais, emolumentos, honorários periciais e demais despesas necessárias ao andamento do feito.

CLÁUSULA 4ª — DAS OBRIGAÇÕES
O CONTRATADO compromete-se a atuar com zelo, diligência e sigilo profissional, mantendo o CONTRATANTE informado sobre o andamento do caso.

CLÁUSULA 5ª — DA VIGÊNCIA E RESCISÃO
Este contrato vigorará até o trânsito em julgado da demanda, podendo ser rescindido por qualquer das partes mediante comunicação escrita, respeitados os honorários proporcionais ao trabalho realizado.

CLÁUSULA 6ª — DO FORO
Fica eleito o foro da comarca de ________________ para dirimir eventuais controvérsias oriundas deste contrato.

{{data.hoje}}.


____________________________            ____________________________
{{cliente.nome}}                         {{escritorio.nome}}`,
  },
  {
    title: 'Declaração de Hipossuficiência Econômica',
    category: 'hipossuficiencia',
    practice_area: 'Cível',
    content: `DECLARAÇÃO DE HIPOSSUFICIÊNCIA ECONÔMICA

Eu, {{cliente.nome}}, inscrito(a) no CPF/CNPJ sob o nº {{cliente.documento}}, residente e domiciliado(a) em {{cliente.endereco}}, declaro, sob as penas da lei, para os fins do art. 98 e seguintes do Código de Processo Civil e do art. 5º, LXXIV, da Constituição Federal, que não possuo condições de arcar com as custas processuais, despesas do processo e honorários advocatícios sem prejuízo do meu sustento e/ou de minha família.

Declaro ainda que as informações acima são verdadeiras e assumo integral responsabilidade pela veracidade desta declaração, ciente de que a falsidade poderá ensejar as sanções civis, administrativas e criminais cabíveis.

{{data.hoje}}.


_______________________________________
{{cliente.nome}}`,
  },
  {
    title: 'Notificação Extrajudicial Padrão',
    category: 'notificacao_extrajudicial',
    practice_area: 'Cível',
    content: `NOTIFICAÇÃO EXTRAJUDICIAL

NOTIFICANTE: {{cliente.nome}}, inscrito(a) no CPF/CNPJ sob o nº {{cliente.documento}}, com endereço em {{cliente.endereco}}.

NOTIFICADO(A): {{processo.parte_contraria}}.

Ref.: {{processo.titulo}}

O(A) NOTIFICANTE, por seu advogado infra-assinado, vem, respeitosamente, NOTIFICAR Vossa Senhoria acerca dos fatos a seguir expostos, concedendo prazo de 05 (cinco) dias úteis, contados do recebimento desta, para manifestação e regularização da situação descrita.

Na hipótese de não atendimento no prazo acima, o(a) NOTIFICANTE adotará, desde já, as medidas judiciais cabíveis, sem prejuízo das perdas e danos e demais cominações legais.

A presente notificação é enviada na forma do art. 726 do Código Civil e serve como constituição em mora do(a) NOTIFICADO(A).

{{data.hoje}}.


_______________________________________
{{escritorio.nome}}
OAB: ______________________`,
  },
];

export async function ensureSeedTemplates(companyId, userId) {
  if (!companyId) return [];
  const existing = await apiClient.entities.DocumentTemplate.filter({ company_id: companyId });
  if (existing.length > 0) return existing;
  const now = new Date().toISOString();
  return apiClient.entities.DocumentTemplate.bulkCreate(
    SEED_TEMPLATES.map((template) => ({
      ...template,
      company_id: companyId,
      version: 1,
      active: true,
      created_by_user_id: userId || '',
      updated_at: now,
    })),
  );
}
