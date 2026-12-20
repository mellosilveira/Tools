export const PORTAL_PATH = '/portal';

export const TEMPLATE_OPTIONS = [
  { value: 'movimento', label: 'Atualização de Andamento' },
  { value: 'audiencia', label: 'Lembrete de Audiência / Perícia' },
  { value: 'documentos', label: 'Cobrança de Documentos Pendentes' },
  { value: 'portal', label: 'Acesso ao Portal do Cliente' },
];

export const TEMPLATE_LABELS = TEMPLATE_OPTIONS.reduce((acc, item) => {
  acc[item.value] = item.label;
  return acc;
}, {});

export const normalizePhone = (value) => {
  const digits = String(value || '').replace(/\D/g, '');
  if (!digits) return '';
  if (digits.length >= 12 && digits.startsWith('55')) return digits;
  return `55${digits}`;
};

export const buildWhatsAppLink = (phone, message) => {
  const number = normalizePhone(phone);
  if (!number) return '';
  return `https://wa.me/${number}?text=${encodeURIComponent(message)}`;
};

export const portalUrl = () => `${window.location.origin}${PORTAL_PATH}`;

const firstName = (value) => String(value || '').trim().split(/\s+/)[0] || 'cliente';

const formatMoment = (value) => {
  if (!value) return '';
  const date = new Date(value);
  if (Number.isNaN(date.getTime())) return '';
  return date.toLocaleString('pt-BR', { dateStyle: 'short', timeStyle: 'short' });
};

export function buildTemplate(kind, context = {}) {
  const { clientName, caseTitle, movementText, deadline, pendingRequests = [] } = context;
  const greeting = `Olá, ${firstName(clientName)}! Tudo bem?`;
  const caseRef = caseTitle ? ` do seu processo "${caseTitle}"` : ' do seu caso';
  const link = portalUrl();

  if (kind === 'audiencia' && deadline) {
    const when = formatMoment(deadline.fatal_due_date);
    const place = deadline.location_or_link ? `\nLocal/Link: ${deadline.location_or_link}` : '';
    return [
      greeting,
      '',
      `Passando para confirmar ${deadline.title}${caseRef}.`,
      when ? `Data e horário: ${when}` : '',
      place,
      '',
      'Recomendamos chegar (ou entrar no link) com 15 minutos de antecedência. Qualquer imprevisto, nos avise por aqui.',
    ].filter(Boolean).join('\n');
  }

  if (kind === 'documentos') {
    const list = pendingRequests.length
      ? pendingRequests.map(item => `- ${item.title}${item.due_date ? ` (até ${new Date(`${item.due_date}T12:00:00`).toLocaleDateString('pt-BR')})` : ''}`).join('\n')
      : '- Nenhuma pendência registrada no momento';
    return [
      greeting,
      '',
      `Para darmos andamento${caseRef}, precisamos dos seguintes documentos:`,
      '',
      list,
      '',
      `Você pode enviar tudo com segurança pelo Portal do Cliente: ${link}`,
      '',
      'Se preferir, também pode responder por aqui com as fotos ou arquivos.',
    ].join('\n');
  }

  if (kind === 'portal') {
    return [
      greeting,
      '',
      'Seu Portal do Cliente está disponível. Por ele você acompanha o andamento dos processos, envia documentos solicitados e consulta os próximos compromissos:',
      link,
      '',
      'O acesso é individual e seguro, com o mesmo e-mail cadastrado no escritório.',
    ].join('\n');
  }

  return [
    greeting,
    '',
    `Temos uma atualização${caseRef}:`,
    '',
    movementText || 'O processo segue em andamento normal, sem pendências da sua parte no momento.',
    '',
    'Seguimos acompanhando cada etapa e avisaremos qualquer novidade. Qualquer dúvida, estamos à disposição.',
  ].join('\n');
}
