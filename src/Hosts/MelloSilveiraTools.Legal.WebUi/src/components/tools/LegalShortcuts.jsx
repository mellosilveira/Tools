import React, { useState } from 'react';
import { apiClient } from '@/api/entityClient';
import { useQuery } from '@tanstack/react-query';
import { Button } from '@/components/ui/button';
import { Card, CardContent } from '@/components/ui/card';
import { ExternalLink, Copy, ShieldCheck } from 'lucide-react';
import { toast } from 'sonner';
import CaseSelect from '@/components/documents/CaseSelect';
import { LEGAL_SHORTCUTS } from '@/lib/legalShortcuts';
import { formatDocNumber } from '@/lib/legalLabels';

export default function LegalShortcuts({ initialCaseId = '' }) {
  const [caseId, setCaseId] = useState(initialCaseId);

  const { data: cases = [] } = useQuery({
    queryKey: ['cases'],
    queryFn: () => apiClient.entities.LegalCase.list('-created_date', 300),
  });

  const legalCase = cases.find((item) => item.id === caseId);

  const { data: client } = useQuery({
    queryKey: ['client', legalCase?.client_id],
    queryFn: async () => {
      const found = await apiClient.entities.Client.filter({ id: legalCase.client_id });
      return found[0] || null;
    },
    enabled: !!legalCase?.client_id,
  });

  const copy = async (value, label) => {
    if (!value) {
      toast.error(`${label} não informado neste processo`);
      return;
    }
    try {
      await navigator.clipboard.writeText(value);
      toast.success(`${label} copiado`);
    } catch {
      toast.error('Não foi possível copiar');
    }
  };

  return (
    <div className="space-y-4">
      <div className="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-3 gap-3">
        {LEGAL_SHORTCUTS.map((shortcut) => (
          <a
            key={shortcut.url}
            href={shortcut.url}
            target="_blank"
            rel="noopener noreferrer"
            className="rounded-xl border bg-card p-3 hover:border-primary/40 transition-colors group flex items-start gap-3"
          >
            <div className="h-9 w-9 rounded-lg bg-primary/5 flex items-center justify-center flex-shrink-0">
              <shortcut.icon className="h-4 w-4 text-primary/70" />
            </div>
            <div className="min-w-0 flex-1">
              <div className="flex items-center justify-between gap-2">
                <p className="text-sm font-medium truncate">{shortcut.label}</p>
                <ExternalLink className="h-3.5 w-3.5 text-muted-foreground group-hover:text-primary flex-shrink-0" />
              </div>
              <p className="text-[11px] text-muted-foreground">{shortcut.description}</p>
            </div>
          </a>
        ))}
      </div>

      <Card>
        <CardContent className="p-4 space-y-3">
          <div className="flex items-center gap-2">
            <ShieldCheck className="h-4 w-4 text-primary" />
            <p className="text-sm font-medium">Copiar dados do processo aberto</p>
          </div>
          <div className="w-full sm:w-80">
            <CaseSelect value={caseId} onChange={setCaseId} placeholder="Selecione um processo" />
          </div>
          <div className="flex flex-wrap gap-2">
            <Button
              variant="outline"
              size="sm"
              disabled={!legalCase}
              onClick={() => copy(legalCase?.cnj_number, 'Nº CNJ')}
            >
              <Copy className="h-3.5 w-3.5 mr-1.5" /> Copiar nº CNJ
            </Button>
            <Button
              variant="outline"
              size="sm"
              disabled={!legalCase}
              onClick={() => copy(client?.document_number ? formatDocNumber(client.document_number) : '', 'CPF/CNPJ do cliente')}
            >
              <Copy className="h-3.5 w-3.5 mr-1.5" /> Copiar CPF/CNPJ do cliente
            </Button>
            <Button
              variant="outline"
              size="sm"
              disabled={!legalCase}
              onClick={() => copy(legalCase?.title, 'Título do processo')}
            >
              <Copy className="h-3.5 w-3.5 mr-1.5" /> Copiar título
            </Button>
          </div>
          {legalCase && (
            <p className="text-[11px] text-muted-foreground">
              {legalCase.title}{legalCase.cnj_number ? ` · ${legalCase.cnj_number}` : ''}{client?.name ? ` · ${client.name}` : ''}
            </p>
          )}
        </CardContent>
      </Card>
    </div>
  );
}
