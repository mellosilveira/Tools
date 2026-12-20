export const CHECKLIST_KITS = [
  {
    id: 'ajuizamento',
    name: 'Ajuizamento Inicial',
    description: 'Da coleta de documentos ao protocolo com comprovante arquivado no Cofre.',
    tasks: [
      { title: 'Coletar procuração e documentos', task_type: 'atendimento', priority: 'alta' },
      { title: 'Validar cálculos e documentos', task_type: 'revisao', priority: 'alta' },
      { title: 'Redigir petição inicial', task_type: 'peticao', priority: 'alta' },
      { title: 'Revisão da controladoria', task_type: 'revisao', priority: 'critica' },
      { title: 'Protocolar e salvar comprovante no Cofre', task_type: 'administrativo', priority: 'critica' },
    ],
  },
  {
    id: 'defesa',
    name: 'Defesa / Contestação',
    description: 'Análise da inicial, provas do cliente, contestação e protocolo.',
    tasks: [
      { title: 'Analisar inicial e documentos', task_type: 'pesquisa', priority: 'alta' },
      { title: 'Solicitar provas ao cliente', task_type: 'atendimento', priority: 'media' },
      { title: 'Elaborar contestação', task_type: 'peticao', priority: 'alta' },
      { title: 'Revisão D-2', task_type: 'revisao', priority: 'critica' },
      { title: 'Protocolar contestação', task_type: 'administrativo', priority: 'critica' },
    ],
  },
  {
    id: 'audiencia',
    name: 'Preparação de Audiência',
    description: 'Logística, orientação ao cliente e registro de ata.',
    tasks: [
      { title: 'Conferir link/endereço da audiência', task_type: 'diligencia', priority: 'alta' },
      { title: 'Orientar cliente via WhatsApp', task_type: 'atendimento', priority: 'alta' },
      { title: 'Revisar testemunhas e provas', task_type: 'revisao', priority: 'alta' },
      { title: 'Registrar ata e desdobramentos', task_type: 'administrativo', priority: 'media' },
    ],
  },
  {
    id: 'encerramento',
    name: 'Encerramento e Prestação de Contas',
    description: 'Alvará, honorários, relatório final e arquivamento.',
    tasks: [
      { title: 'Conferir alvará/sucumbência', task_type: 'administrativo', priority: 'alta' },
      { title: 'Conferir honorários e custas no Financeiro', task_type: 'administrativo', priority: 'alta' },
      { title: 'Enviar relatório final ao cliente', task_type: 'atendimento', priority: 'alta' },
      { title: 'Arquivar processo no Cofre', task_type: 'administrativo', priority: 'media' },
    ],
  },
];
