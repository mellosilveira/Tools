import React from 'react';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { Label } from '@/components/ui/label';
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from '@/components/ui/select';
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card';
import { Loader2, Search, UserCheck, Inbox } from 'lucide-react';
import { cn } from '@/lib/utils';
import { OAB_UFS, onlyDigits } from '@/lib/publicacoes';

export default function DjenSearchPanel({ oabs, mode, onModeChange, form, setForm, onSync, syncing, onManageOabs, canSync = true }) {
  const monitored = oabs.find(oab => oab.id === form.selectedOabId);
  const set = (key, value) => setForm(prev => ({ ...prev, [key]: value }));
  const canSearch = mode === 'oab'
    ? !!((monitored?.oab_number || onlyDigits(form.manualOabNumber)) && (monitored?.oab_uf || form.manualOabUf))
    : onlyDigits(form.processoNumber).length === 20;

  return (
    <Card>
      <CardHeader className="pb-3">
        <div className="flex flex-wrap items-start justify-between gap-2">
          <div>
            <CardTitle className="font-heading text-base flex items-center gap-2">
              <Inbox className="h-4 w-4 text-primary/70" /> Consulta ao DJEN/CNJ
            </CardTitle>
            <CardDescription>Diário de Justiça Eletrônico Nacional · API pública e gratuita</CardDescription>
          </div>
          <Button variant="outline" size="sm" onClick={onManageOabs}>
            <UserCheck className="h-3.5 w-3.5 mr-1.5" /> OABs monitoradas
          </Button>
        </div>
      </CardHeader>
      <CardContent className="space-y-4">
        <div className="inline-flex items-center gap-1 rounded-lg bg-muted p-1">
          {[{ key: 'oab', label: 'Por OAB' }, { key: 'processo', label: 'Por processo' }].map(item => (
            <button
              key={item.key}
              type="button"
              onClick={() => onModeChange(item.key)}
              className={cn(
                'px-3 py-1.5 rounded-md text-xs font-medium transition-colors',
                mode === item.key ? 'bg-background shadow-sm text-foreground' : 'text-muted-foreground hover:text-foreground'
              )}
            >
              {item.label}
            </button>
          ))}
        </div>

        {mode === 'oab' ? (
          <div className="grid grid-cols-1 sm:grid-cols-4 gap-3">
            <div className="space-y-1.5 sm:col-span-2">
              <Label>OAB monitorada</Label>
              <Select
                value={form.selectedOabId || 'avulsa'}
                onValueChange={v => set('selectedOabId', v === 'avulsa' ? '' : v)}
              >
                <SelectTrigger><SelectValue placeholder="Selecione" /></SelectTrigger>
                <SelectContent>
                  <SelectItem value="avulsa">Consulta avulsa</SelectItem>
                  {oabs.map(oab => (
                    <SelectItem key={oab.id} value={oab.id}>
                      {oab.lawyer_name ? `${oab.lawyer_name} · ` : ''}OAB {oab.oab_number}/{oab.oab_uf}
                    </SelectItem>
                  ))}
                </SelectContent>
              </Select>
            </div>
            <div className="space-y-1.5">
              <Label>OAB</Label>
              <Input
                value={monitored ? monitored.oab_number : form.manualOabNumber}
                onChange={e => set('manualOabNumber', e.target.value)}
                placeholder="123456"
                disabled={!!monitored}
              />
            </div>
            <div className="space-y-1.5">
              <Label>UF</Label>
              <Select
                value={monitored ? monitored.oab_uf : form.manualOabUf}
                onValueChange={v => set('manualOabUf', v)}
                disabled={!!monitored}
              >
                <SelectTrigger><SelectValue placeholder="UF" /></SelectTrigger>
                <SelectContent>
                  {OAB_UFS.map(uf => <SelectItem key={uf} value={uf}>{uf}</SelectItem>)}
                </SelectContent>
              </Select>
            </div>
          </div>
        ) : (
          <div className="space-y-1.5">
            <Label>Número CNJ</Label>
            <Input
              value={form.processoNumber}
              onChange={e => set('processoNumber', e.target.value)}
              placeholder="0000000-00.0000.0.00.0000"
              className="font-mono"
            />
          </div>
        )}

        <div className="grid grid-cols-1 sm:grid-cols-3 gap-3 items-end">
          <div className="space-y-1.5">
            <Label>Disponibilizadas de</Label>
            <Input type="date" value={form.dateFrom} onChange={e => set('dateFrom', e.target.value)} />
          </div>
          <div className="space-y-1.5">
            <Label>até</Label>
            <Input type="date" value={form.dateTo} onChange={e => set('dateTo', e.target.value)} />
          </div>
          <Button onClick={onSync} disabled={syncing || !canSearch || !canSync}>
            {syncing ? <Loader2 className="h-4 w-4 mr-2 animate-spin" /> : <Search className="h-4 w-4 mr-2" />}
            Buscar no DJEN
          </Button>
        </div>

        <p className="text-[11px] text-muted-foreground">
          {canSync
            ? 'Nada é importado automaticamente: as publicações encontradas só entram no sistema quando você executa a busca.'
            : 'Seu perfil tem acesso somente para leitura: você pode consultar as publicações já importadas, mas não executar novas buscas.'}
        </p>

        <p className="text-[11px] text-muted-foreground">
          Se o CNJ estiver indisponível, consulte direto no portal oficial:{' '}
          <a href="https://comunica.pje.jus.br/" target="_blank" rel="noopener noreferrer" className="text-primary hover:underline font-medium">
            comunica.pje.jus.br
          </a>
        </p>
      </CardContent>
    </Card>
  );
}
