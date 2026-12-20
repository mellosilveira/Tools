export const AI_DISCLAIMER = 'Conteúdo gerado por IA externa configurada pelo escritório — revisão humana obrigatória (Recomendação CFOAB nº 001/2024).';

export const AI_PROVIDERS = [
  {
    value: 'gemini',
    label: 'Google Gemini (AI Studio)',
    free: true,
    defaultModel: 'gemini-2.5-flash',
    keyUrl: 'https://aistudio.google.com/app/apikey',
    hint: 'Plano gratuito no Google AI Studio.',
  },
  {
    value: 'groq',
    label: 'Groq',
    free: true,
    defaultModel: 'llama-3.3-70b-versatile',
    keyUrl: 'https://console.groq.com/keys',
    hint: 'Respostas muito rápidas, com plano gratuito.',
  },
  {
    value: 'openrouter',
    label: 'OpenRouter',
    free: true,
    defaultModel: 'meta-llama/llama-3.3-70b-instruct:free',
    keyUrl: 'https://openrouter.ai/keys',
    hint: 'Modelos gratuitos (sufixo :free) e pagos na mesma chave.',
  },
  {
    value: 'openai',
    label: 'OpenAI',
    free: false,
    defaultModel: 'gpt-4o-mini',
    keyUrl: 'https://platform.openai.com/api-keys',
    hint: 'Conta própria OpenAI.',
  },
  {
    value: 'anthropic',
    label: 'Anthropic (Claude)',
    free: false,
    defaultModel: 'claude-3-5-sonnet-latest',
    keyUrl: 'https://console.anthropic.com/settings/keys',
    hint: 'Conta própria Anthropic.',
  },
  {
    value: 'custom_openai_compatible',
    label: 'Compatível com OpenAI (Ollama, DeepSeek, Azure...)',
    free: false,
    defaultModel: 'llama3.1',
    keyUrl: '',
    hint: 'Qualquer servidor com endpoint /chat/completions.',
  },
];

export const PROVIDER_BY_VALUE = AI_PROVIDERS.reduce((acc, item) => {
  acc[item.value] = item;
  return acc;
}, {});

export const FREE_PROVIDER_CARDS = AI_PROVIDERS.filter((item) => item.free);

export const CONFIDENTIALITY_LEVELS = ['público', 'interno', 'confidencial', 'restrito'];

export const CONFIDENTIALITY_LABELS = {
  'público': 'Público',
  'interno': 'Interno',
  'confidencial': 'Confidencial',
  'restrito': 'Restrito',
};

export const AI_TASKS = {
  publication_analysis: {
    title: 'Analisar intimação com IA',
    description: 'Resume o teor em 3 tópicos, identifica o tipo de ato e sugere o prazo.',
  },
  movements_explain: {
    title: 'Explicar para o cliente',
    description: 'Traduz os andamentos em linguagem simples, pronto para o WhatsApp.',
  },
  document_summary: {
    title: 'Resumir documento com IA',
    description: 'Resumo executivo, datas citadas e pontos de atenção.',
  },
};

export const ACT_TYPE_LABELS = {
  'sentença': 'Sentença',
  'despacho': 'Despacho',
  'audiência': 'Audiência',
  'prazo': 'Prazo',
  'outro': 'Outro ato',
};
