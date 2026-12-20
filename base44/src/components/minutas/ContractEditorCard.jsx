import React from 'react';
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card';
import { Button } from '@/components/ui/button';
import { Textarea } from '@/components/ui/textarea';
import { Badge } from '@/components/ui/badge';
import {
  Printer, FileDown, Copy, Save, History, Sparkles, ShieldCheck, Wand2, Loader2,
} from 'lucide-react';

export default function ContractEditorCard({
  contract, content, onChange, onSave, onNewVersion, saving, onPrint, onDownload, onCopy, onOpenAi,
}) {
  return (
    <Card>
      <CardHeader className="pb-3 flex-row items-center justify-between space-y-0">
        <CardTitle className="font-heading text-base flex items-center gap-2">
          Texto da minuta
          <Badge variant="outline" className="text-[10px]">v{contract.version_number || 1}</Badge>
        </CardTitle>
        <div className="flex items-center gap-1.5 flex-wrap justify-end">
          <Button variant="outline" size="sm" onClick={onPrint}>
            <Printer className="h-3.5 w-3.5 mr-1.5" /> Imprimir / PDF
          </Button>
          <Button variant="outline" size="sm" onClick={onDownload}>
            <FileDown className="h-3.5 w-3.5 mr-1.5" /> .doc
          </Button>
          <Button variant="outline" size="sm" onClick={onCopy}>
            <Copy className="h-3.5 w-3.5 mr-1.5" /> Copiar
          </Button>
        </div>
      </CardHeader>
      <CardContent className="space-y-3">
        <Textarea
          value={content}
          onChange={(event) => onChange(event.target.value)}
          placeholder="Escreva ou gere o texto da minuta..."
          className="min-h-[420px] font-serif text-[13px] leading-relaxed"
        />

        <div className="flex flex-wrap items-center gap-2">
          <Button onClick={onSave} disabled={saving}>
            {saving ? <Loader2 className="h-4 w-4 mr-1.5 animate-spin" /> : <Save className="h-4 w-4 mr-1.5" />}
            Salvar
          </Button>
          <Button variant="outline" onClick={onNewVersion} disabled={saving}>
            <History className="h-4 w-4 mr-1.5" /> Salvar como Nova Versão
          </Button>
          <div className="flex-1" />
          <Button variant="outline" size="sm" onClick={() => onOpenAi('minuta_review')}>
            <ShieldCheck className="h-3.5 w-3.5 mr-1.5" /> Revisar Cláusulas e Riscos (IA)
          </Button>
          <Button variant="outline" size="sm" onClick={() => onOpenAi('minuta_rewrite')}>
            <Wand2 className="h-3.5 w-3.5 mr-1.5" /> Ajustar Redação Jurídica (IA)
          </Button>
        </div>

        <p className="text-[11px] text-muted-foreground flex items-start gap-1.5">
          <Sparkles className="h-3.5 w-3.5 text-primary/60 flex-shrink-0 mt-0.5" />
          Os botões de IA usam apenas o provedor configurado pelo escritório (BYOK) e ficam bloqueados para conteúdos acima do nível de sigilo permitido. O módulo funciona normalmente sem IA.
        </p>
      </CardContent>
    </Card>
  );
}
