import {
  Landmark, MessageSquare, Scale, BookOpen, BadgeCheck, Building2,
} from 'lucide-react';

export const LEGAL_SHORTCUTS = [
  {
    label: 'Domicílio Judicial Eletrônico',
    description: 'CNJ · citações e intimações',
    url: 'https://domicilio-eletronico.pje.jus.br',
    icon: Landmark,
  },
  {
    label: 'Comunicações DJEN',
    description: 'CNJ · Diário de Justiça Nacional',
    url: 'https://comunica.pje.jus.br',
    icon: MessageSquare,
  },
  {
    label: 'Portal PJe / Jus.br',
    description: 'Processo Judicial Eletrônico',
    url: 'https://www.jus.br',
    icon: Scale,
  },
  {
    label: 'Legislação Federal',
    description: 'Planalto · leis e decretos',
    url: 'https://www4.planalto.gov.br/legislacao',
    icon: BookOpen,
  },
  {
    label: 'Cadastro Nacional dos Advogados',
    description: 'OAB · CNA',
    url: 'https://cna.oab.org.br',
    icon: BadgeCheck,
  },
  {
    label: 'Comprovante CNPJ',
    description: 'Receita Federal',
    url: 'https://solucoes.receita.fazenda.gov.br/Servicos/cnpjreva/Cnpjreva_Solicitacao.asp',
    icon: Building2,
  },
];
