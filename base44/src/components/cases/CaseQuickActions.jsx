import React from 'react';
import { Link } from 'react-router-dom';
import { Button } from '@/components/ui/button';
import {
  DropdownMenu, DropdownMenuContent, DropdownMenuItem, DropdownMenuLabel,
  DropdownMenuSeparator, DropdownMenuTrigger,
} from '@/components/ui/dropdown-menu';
import { Calculator, Copy, ExternalLink, ChevronDown } from 'lucide-react';
import { toast } from 'sonner';
import { LEGAL_SHORTCUTS } from '@/lib/legalShortcuts';

export default function CaseQuickActions({ legalCase }) {
  const copyCnj = async () => {
    try {
      await navigator.clipboard.writeText(legalCase?.cnj_number || '');
      toast.success('Nº CNJ copiado');
    } catch {
      toast.error('Não foi possível copiar');
    }
  };

  return (
    <div className="flex flex-wrap items-center gap-2">
      <Button asChild variant="outline" size="sm">
        <Link to={`/ferramentas?case=${legalCase.id}`}>
          <Calculator className="h-3.5 w-3.5 mr-1.5" /> Atualizar valores
        </Link>
      </Button>

      {legalCase.cnj_number && (
        <Button variant="outline" size="sm" onClick={copyCnj}>
          <Copy className="h-3.5 w-3.5 mr-1.5" /> Copiar CNJ
        </Button>
      )}

      <DropdownMenu>
        <DropdownMenuTrigger asChild>
          <Button variant="outline" size="sm">
            <ExternalLink className="h-3.5 w-3.5 mr-1.5" /> Atalhos oficiais
            <ChevronDown className="h-3 w-3 ml-1" />
          </Button>
        </DropdownMenuTrigger>
        <DropdownMenuContent align="start" className="w-64">
          <DropdownMenuLabel className="text-[10px] uppercase tracking-wider text-muted-foreground">
            Portais oficiais
          </DropdownMenuLabel>
          <DropdownMenuSeparator />
          {LEGAL_SHORTCUTS.map((shortcut) => (
            <DropdownMenuItem key={shortcut.url} asChild>
              <a href={shortcut.url} target="_blank" rel="noopener noreferrer">
                <shortcut.icon className="h-3.5 w-3.5 mr-2 text-muted-foreground" />
                <span className="text-xs">{shortcut.label}</span>
              </a>
            </DropdownMenuItem>
          ))}
        </DropdownMenuContent>
      </DropdownMenu>
    </div>
  );
}
