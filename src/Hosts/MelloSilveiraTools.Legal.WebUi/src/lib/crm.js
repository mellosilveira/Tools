export const LEAD_STAGES = {
  novo_contato: 'Novo contato',
  em_triagem: 'Em triagem',
  proposta_enviada: 'Proposta enviada',
  fechado: 'Fechado',
  arquivado: 'Arquivado',
};

export const LEAD_STAGE_ORDER = ['novo_contato', 'em_triagem', 'proposta_enviada', 'fechado', 'arquivado'];

export const LEAD_ORIGINS = {
  indicacao: 'Indicação',
  whatsapp: 'WhatsApp',
  site: 'Site',
  redes_sociais: 'Redes sociais',
  outro: 'Outro',
};

export const LEAD_STAGE_STYLES = {
  novo_contato: 'border-blue-500/30 bg-blue-500/10 text-blue-700 dark:text-blue-400',
  em_triagem: 'border-yellow-500/30 bg-yellow-500/10 text-yellow-700 dark:text-yellow-400',
  proposta_enviada: 'border-purple-500/30 bg-purple-500/10 text-purple-700 dark:text-purple-400',
  fechado: 'border-emerald-500/30 bg-emerald-500/10 text-emerald-700 dark:text-emerald-400',
  arquivado: 'border-muted bg-muted text-muted-foreground',
};

export const formatLeadValue = (value) => {
  if (value === null || value === undefined || value === '') return '—';
  return Number(value).toLocaleString('pt-BR', { style: 'currency', currency: 'BRL' });
};
