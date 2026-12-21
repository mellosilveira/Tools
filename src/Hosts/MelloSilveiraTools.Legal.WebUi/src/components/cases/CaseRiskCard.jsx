import React, { useEffect, useState } from 'react';
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { Label } from '@/components/ui/label';
import { Badge } from '@/components/ui/badge';
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from '@/components/ui/select';
import { cn } from '@/lib/utils';
import { Loader2, Save, ShieldAlert } from 'lucide-react';
import { OUTCOME_STATUS, RISK_LEVELS } from '@/lib/reports';
import { formatCurrency } from '@/lib/legalLabels';

export default function CaseRiskCard({ legalCase, canEdit, onSave, saving }) {
  const [form, setForm] = useState({
    risk_level: legalCase.risk_level || 'nao_avaliado',
    provisioned_value: legalCase.provisioned_value ?? '',
    outcome_status: legalCase.outcome_status || 'em_andamento',
  });

  useEffect(() => {
    setForm({
      risk_level: legalCase.risk_level || 'nao_avaliado',
      provisioned_value: legalCase.provisioned_value ?? '',
      outcome_status: legalCase.outcome_status || 'em_andamento',
    });
  }, [legalCase.id, legalCase.risk_level, legalCase.provisioned_value, legalCase.outcome_status]);

  const risk = RISK_LEVELS[form.risk_level] || RISK_LEVELS.nao_avaliado;
  const outcome = OUTCOME_STATUS[form.outcome_status] || OUTCOME_STATUS.em_andamento;
  const dirty = form.risk_level !== (legalCase.risk_level || 'nao_avaliado')
    || String(form.provisioned_value) !== String(legalCase.provisioned_value ?? '')
    || form.outcome_status !== (legalCase.outcome_status || 'em_andamento');

  return (
    <Card>
      <CardHeader className="pb-3">
        <CardTitle className="font-heading text-base flex items-center gap-2">
          <ShieldAlert className="h-4 w-4 text-primary/70" /> Provisionamento de risco
        </CardTitle>
      </CardHeader>
      <CardContent className="space-y-4">
        <div className="flex flex-wrap items-center gap-2">
          <Badge variant="outline" className={cn('text-[10px] border', risk.className)}>Risco: {risk.label}</Badge>
          <Badge variant="outline" className={cn('text-[10px] border', outcome.className)}>{outcome.label}</Badge>
          <span className="text-xs text-muted-foreground">
            Provisionado: <strong className="text-foreground">{formatCurrency(Number(form.provisioned_value) || 0)}</strong>
          </span>
        </div>

        <div className="grid grid-cols-1 sm:grid-cols-3 gap-3">
          <div className="space-y-2">
            <Label>Classificação de risco</Label>
            <Select
              value={form.risk_level}
              onValueChange={value => setForm(prev => ({ ...prev, risk_level: value }))}
              disabled={!canEdit}
            >
              <SelectTrigger><SelectValue /></SelectTrigger>
              <SelectContent>
                {Object.entries(RISK_LEVELS).map(([value, meta]) => (
                  <SelectItem key={value} value={value}>{meta.label}</SelectItem>
                ))}
              </SelectContent>
            </Select>
          </div>

          <div className="space-y-2">
            <Label htmlFor="provisioned-value">Valor provisionado (R$)</Label>
            <Input
              id="provisioned-value"
              type="number"
              step="0.01"
              min="0"
              value={form.provisioned_value}
              onChange={e => setForm(prev => ({ ...prev, provisioned_value: e.target.value }))}
              placeholder="0,00"
              disabled={!canEdit}
            />
          </div>

          <div className="space-y-2">
            <Label>Resultado</Label>
            <Select
              value={form.outcome_status}
              onValueChange={value => setForm(prev => ({ ...prev, outcome_status: value }))}
              disabled={!canEdit}
            >
              <SelectTrigger><SelectValue /></SelectTrigger>
              <SelectContent>
                {Object.entries(OUTCOME_STATUS).map(([value, meta]) => (
                  <SelectItem key={value} value={value}>{meta.label}</SelectItem>
                ))}
              </SelectContent>
            </Select>
          </div>
        </div>

        {canEdit && (
          <div className="flex justify-end">
            <Button
              size="sm"
              disabled={!dirty || saving}
              onClick={() => onSave({
                risk_level: form.risk_level,
                provisioned_value: form.provisioned_value === '' ? undefined : Number(form.provisioned_value),
                outcome_status: form.outcome_status,
              })}
            >
              {saving ? <Loader2 className="h-3.5 w-3.5 mr-1.5 animate-spin" /> : <Save className="h-3.5 w-3.5 mr-1.5" />}
              Salvar gestão de risco
            </Button>
          </div>
        )}
      </CardContent>
    </Card>
  );
}
