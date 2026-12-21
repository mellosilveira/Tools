import React, { useState } from 'react';
import { apiClient } from '@/api/entityClient';
import { useQuery } from '@tanstack/react-query';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { Label } from '@/components/ui/label';
import { Card, CardContent } from '@/components/ui/card';
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from '@/components/ui/select';
import { Loader2, Calculator, Copy, Save, ShieldAlert } from 'lucide-react';
import { toast } from 'sonner';
import CaseSelect from '@/components/documents/CaseSelect';
import IndicesTable from './IndicesTable';
import { useAccessControl } from '@/hooks/useAccessControl';
import { MONETARY_INDEXES, formatBRL, formatPercent, buildMemoryText } from '@/lib/monetary';

const parseNumber = (value) => Number(String(value || '0').replace(/\./g, '').replace(',', '.')) || 0;

export default function MonetaryCalculator({ initialCaseId = '', initialIndex = 'ipca', initialStartDate = '' }) {
  const { currentUser } = useAccessControl();
  const [form, setForm] = useState({
    valor: '',
    data_inicial: initialStartDate || '',
    data_final: '',
    index: initialIndex || 'ipca',
    juros_mensal: '',
  });
  const [result, setResult] = useState(null);
  const [loading, setLoading] = useState(false);
  const [caseId, setCaseId] = useState(initialCaseId);
  const [saving, setSaving] = useState(false);

  const { data: cases = [] } = useQuery({
    queryKey: ['cases'],
    queryFn: () => apiClient.entities.LegalCase.list('-created_date', 300),
  });

  const legalCase = cases.find((item) => item.id === caseId);

  const handleCalculate = async () => {
    if (!form.valor || !form.data_inicial || !form.data_final) {
      toast.error('Informe o valor original e o período do cálculo');
      return;
    }
    setLoading(true);
    try {
      const response = await apiClient.functions.invoke('bcbIndices', {
        valor: parseNumber(form.valor),
        data_inicial: form.data_inicial,
        data_final: form.data_final,
        index: form.index,
        juros_mensal: form.juros_mensal ? parseNumber(form.juros_mensal) : 0,
      });
      const data = response.data || {};
      if (!data.ok) {
        toast.error(data.error || 'Não foi possível calcular agora.');
        return;
      }
      setResult(data);
    } catch (error) {
      toast.error(error?.response?.data?.error || 'Não foi possível consultar o Banco Central agora.');
    } finally {
      setLoading(false);
    }
  };

  const memoryText = result ? buildMemoryText(result, form, legalCase?.title) : '';

  const handleCopy = async () => {
    try {
      await navigator.clipboard.writeText(memoryText);
      toast.success('Memória de cálculo copiada');
    } catch {
      toast.error('Não foi possível copiar');
    }
  };

  const handleSaveToCase = async () => {
    if (!caseId) {
      toast.error('Selecione o processo para salvar o cálculo');
      return;
    }
    setSaving(true);
    try {
      await apiClient.entities.CaseComment.create({
        case_id: caseId,
        case_title: legalCase?.title || '',
        text: memoryText,
        user_id: currentUser?.id || '',
        user_name: currentUser?.full_name || '',
        company_id: currentUser?.company_id || '',
      });
      toast.success('Cálculo salvo nas notas do processo');
    } catch {
      toast.error('Não foi possível salvar nas notas do processo');
    } finally {
      setSaving(false);
    }
  };

  return (
    <div className="space-y-4">
      <Card>
        <CardContent className="p-4 space-y-3">
          <div className="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-4 gap-3">
            <div className="space-y-1.5">
              <Label>Valor original (R$) *</Label>
              <Input
                inputMode="decimal"
                value={form.valor}
                onChange={(e) => setForm((prev) => ({ ...prev, valor: e.target.value }))}
                placeholder="10.000,00"
              />
            </div>
            <div className="space-y-1.5">
              <Label>Data inicial *</Label>
              <Input
                type="date"
                value={form.data_inicial}
                onChange={(e) => setForm((prev) => ({ ...prev, data_inicial: e.target.value }))}
              />
            </div>
            <div className="space-y-1.5">
              <Label>Data final *</Label>
              <Input
                type="date"
                value={form.data_final}
                onChange={(e) => setForm((prev) => ({ ...prev, data_final: e.target.value }))}
              />
            </div>
            <div className="space-y-1.5">
              <Label>Índice oficial</Label>
              <Select value={form.index} onValueChange={(value) => setForm((prev) => ({ ...prev, index: value }))}>
                <SelectTrigger><SelectValue /></SelectTrigger>
                <SelectContent>
                  {MONETARY_INDEXES.map((item) => (
                    <SelectItem key={item.value} value={item.value}>{item.label}</SelectItem>
                  ))}
                </SelectContent>
              </Select>
            </div>
          </div>

          <div className="grid grid-cols-1 sm:grid-cols-3 gap-3 items-end">
            <div className="space-y-1.5">
              <Label>Juros moratórios (% ao mês)</Label>
              <Input
                inputMode="decimal"
                value={form.juros_mensal}
                onChange={(e) => setForm((prev) => ({ ...prev, juros_mensal: e.target.value }))}
                placeholder="1 (opcional, simples)"
              />
            </div>
            <Button onClick={handleCalculate} disabled={loading} className="sm:col-span-1">
              {loading ? <Loader2 className="h-4 w-4 mr-1.5 animate-spin" /> : <Calculator className="h-4 w-4 mr-1.5" />}
              Calcular atualização
            </Button>
          </div>

          <p className="text-[11px] text-muted-foreground flex items-start gap-1.5">
            <ShieldAlert className="h-3.5 w-3.5 text-primary/60 flex-shrink-0 mt-0.5" />
            Cálculo estimativo baseado nas séries públicas oficiais do BCB (SGS) — conferir critérios da sentença/contrato antes do protocolo.
          </p>
        </CardContent>
      </Card>

      {result && (
        <div className="space-y-3">
          <div className="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-4 gap-3">
            <Card>
              <CardContent className="p-3">
                <p className="text-[10px] uppercase tracking-wider text-muted-foreground">Valor original</p>
                <p className="text-lg font-semibold tabular-nums mt-0.5">{formatBRL(result.valor_original)}</p>
              </CardContent>
            </Card>
            <Card>
              <CardContent className="p-3">
                <p className="text-[10px] uppercase tracking-wider text-muted-foreground">Correção monetária</p>
                <p className="text-lg font-semibold tabular-nums mt-0.5">{formatBRL(result.correction)}</p>
                <p className="text-[11px] text-muted-foreground">{formatPercent(result.correction_pct)} · fator {result.factor}</p>
              </CardContent>
            </Card>
            <Card>
              <CardContent className="p-3">
                <p className="text-[10px] uppercase tracking-wider text-muted-foreground">Juros moratórios</p>
                <p className="text-lg font-semibold tabular-nums mt-0.5">{formatBRL(result.interest)}</p>
                <p className="text-[11px] text-muted-foreground">
                  {result.interest > 0 ? `${formatPercent(result.monthly_interest)} a.m. · ${result.interest_months} meses` : 'não aplicados'}
                </p>
              </CardContent>
            </Card>
            <Card className="border-primary/30 bg-primary/5">
              <CardContent className="p-3">
                <p className="text-[10px] uppercase tracking-wider text-primary">Valor total atualizado</p>
                <p className="text-xl font-bold tabular-nums mt-0.5 text-primary">{formatBRL(result.total)}</p>
              </CardContent>
            </Card>
          </div>

          <IndicesTable rows={result.rows} indexLabel={result.index_label} />

          <div className="flex flex-wrap items-end gap-2">
            <Button variant="outline" size="sm" onClick={handleCopy}>
              <Copy className="h-3.5 w-3.5 mr-1.5" /> Copiar memória de cálculo
            </Button>
            <div className="w-full sm:w-64">
              <CaseSelect value={caseId} onChange={setCaseId} placeholder="Processo para salvar as notas" />
            </div>
            <Button size="sm" onClick={handleSaveToCase} disabled={saving || !caseId}>
              {saving ? <Loader2 className="h-3.5 w-3.5 mr-1.5 animate-spin" /> : <Save className="h-3.5 w-3.5 mr-1.5" />}
              Salvar nas notas do processo
            </Button>
          </div>
          <p className="text-[10px] text-muted-foreground">
            {result.entries_count} índice(s) oficiais considerados ({result.first_entry} a {result.last_entry}) · fonte: {result.source}
          </p>
        </div>
      )}
    </div>
  );
}
