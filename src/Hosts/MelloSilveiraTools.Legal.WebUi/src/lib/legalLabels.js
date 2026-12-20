export const PERSON_TYPE_LABELS = { PF: 'Pessoa Física', PJ: 'Pessoa Jurídica' };

export const CLIENT_STATUS = {
  ativo: { label: 'Ativo', className: 'bg-emerald-50 text-emerald-700 border-emerald-200' },
  prospect: { label: 'Prospect', className: 'bg-sky-50 text-sky-700 border-sky-200' },
  inativo: { label: 'Inativo', className: 'bg-muted text-muted-foreground border-border' },
};

export const CASE_TYPE_LABELS = {
  contencioso: 'Contencioso',
  consultivo: 'Consultivo',
  contrato: 'Contrato',
};

export const PRACTICE_AREAS = [
  'Cível', 'Trabalhista', 'Previdenciário', 'Tributário',
  'Societário', 'Família', 'Imobiliário', 'Outro',
];

export const CASE_STATUS = {
  ativo: { label: 'Ativo', className: 'bg-emerald-50 text-emerald-700 border-emerald-200' },
  suspenso: { label: 'Suspenso', className: 'bg-amber-50 text-amber-700 border-amber-200' },
  encerrado: { label: 'Encerrado', className: 'bg-muted text-muted-foreground border-border' },
  arquivado: { label: 'Arquivado', className: 'bg-muted text-muted-foreground border-border' },
};

export const CONFIDENTIALITY_LABELS = {
  'público': 'Público',
  'interno': 'Interno',
  'confidencial': 'Confidencial',
  'restrito': 'Restrito',
};

export const formatCNJ = (value) => {
  const digits = (value || '').replace(/\D/g, '').slice(0, 20);
  if (!digits) return '';
  const parts = [
    digits.slice(0, 7),
    digits.slice(7, 9),
    digits.slice(9, 13),
    digits.slice(13, 14),
    digits.slice(14, 16),
    digits.slice(16, 20),
  ];
  let out = parts[0];
  if (parts[1]) out += `-${parts[1]}`;
  if (parts[2]) out += `.${parts[2]}`;
  if (parts[3]) out += `.${parts[3]}`;
  if (parts[4]) out += `.${parts[4]}`;
  if (parts[5]) out += `.${parts[5]}`;
  return out;
};

export const formatDocNumber = (value) => {
  const digits = (value || '').replace(/\D/g, '').slice(0, 14);
  if (digits.length <= 11) {
    return digits
      .replace(/(\d{3})(\d)/, '$1.$2')
      .replace(/(\d{3})(\d)/, '$1.$2')
      .replace(/(\d{3})(\d{1,2})$/, '$1-$2');
  }
  return digits
    .replace(/(\d{2})(\d)/, '$1.$2')
    .replace(/(\d{3})(\d)/, '$1.$2')
    .replace(/(\d{3})(\d)/, '$1/$2')
    .replace(/(\d{4})(\d{1,2})$/, '$1-$2');
};

export const formatCurrency = (value) => {
  if (value === undefined || value === null || value === '') return '—';
  return Number(value).toLocaleString('pt-BR', { style: 'currency', currency: 'BRL' });
};
