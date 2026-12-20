export const TRIAGE_STATUS = {
  nova: { label: 'Nova', className: 'bg-sky-50 text-sky-700 border-sky-200' },
  lida: { label: 'Lida', className: 'bg-muted text-muted-foreground border-border' },
  prazo_criado: { label: 'Prazo criado', className: 'bg-emerald-50 text-emerald-700 border-emerald-200' },
  descartada: { label: 'Descartada', className: 'bg-red-50 text-red-700 border-red-200' },
};

export const OAB_UFS = [
  'AC', 'AL', 'AP', 'AM', 'BA', 'CE', 'DF', 'ES', 'GO', 'MA', 'MT', 'MS', 'MG',
  'PA', 'PB', 'PR', 'PE', 'PI', 'RJ', 'RN', 'RS', 'RO', 'RR', 'SC', 'SP', 'SE', 'TO',
];

export const TRIBUNAL_OPTIONS = [
  { value: 'tjac', label: 'TJAC' }, { value: 'tjal', label: 'TJAL' }, { value: 'tjap', label: 'TJAP' },
  { value: 'tjam', label: 'TJAM' }, { value: 'tjba', label: 'TJBA' }, { value: 'tjce', label: 'TJCE' },
  { value: 'tjdft', label: 'TJDFT' }, { value: 'tjes', label: 'TJES' }, { value: 'tjgo', label: 'TJGO' },
  { value: 'tjma', label: 'TJMA' }, { value: 'tjmt', label: 'TJMT' }, { value: 'tjms', label: 'TJMS' },
  { value: 'tjmg', label: 'TJMG' }, { value: 'tjpa', label: 'TJPA' }, { value: 'tjpb', label: 'TJPB' },
  { value: 'tjpr', label: 'TJPR' }, { value: 'tjpe', label: 'TJPE' }, { value: 'tjpi', label: 'TJPI' },
  { value: 'tjrj', label: 'TJRJ' }, { value: 'tjrn', label: 'TJRN' }, { value: 'tjrs', label: 'TJRS' },
  { value: 'tjro', label: 'TJRO' }, { value: 'tjrr', label: 'TJRR' }, { value: 'tjsc', label: 'TJSC' },
  { value: 'tjse', label: 'TJSE' }, { value: 'tjsp', label: 'TJSP' }, { value: 'tjto', label: 'TJTO' },
  { value: 'trf1', label: 'TRF1' }, { value: 'trf2', label: 'TRF2' }, { value: 'trf3', label: 'TRF3' },
  { value: 'trf4', label: 'TRF4' }, { value: 'trf5', label: 'TRF5' }, { value: 'trf6', label: 'TRF6' },
  { value: 'stj', label: 'STJ' }, { value: 'tst', label: 'TST' }, { value: 'tse', label: 'TSE' },
  { value: 'stm', label: 'STM' },
];

export const onlyDigits = (value) => String(value ?? '').replace(/\D/g, '');

export const formatPublicationDate = (value) => {
  const raw = String(value ?? '').slice(0, 10);
  if (!/^\d{4}-\d{2}-\d{2}$/.test(raw)) return '—';
  const [year, month, day] = raw.split('-');
  return `${day}/${month}/${year}`;
};

export const publicationExcerpt = (text, size = 240) => {
  const clean = String(text ?? '').replace(/\s+/g, ' ').trim();
  if (clean.length <= size) return clean;
  return `${clean.slice(0, size)}…`;
};

export const buildDeadlineDescription = (publication) => {
  const header = `Publicação DJEN de ${formatPublicationDate(publication?.available_date)}`;
  const meta = [publication?.court_acronym, publication?.communication_type].filter(Boolean).join(' · ');
  const body = publicationExcerpt(publication?.content_text, 700);
  return [header, meta, body].filter(Boolean).join('\n');
};
