import React, { useEffect, useState } from 'react';
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { Label } from '@/components/ui/label';
import { Switch } from '@/components/ui/switch';
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from '@/components/ui/select';
import { Loader2, Save } from 'lucide-react';
import {
  LIFECYCLE, LIFECYCLE_ORDER, SIGNATURE_METHODS, READJUSTMENT_INDEXES, CONFIDENTIALITY_LEVELS,
} from '@/lib/minutas';

export default function ContractMetaCard({ contract, onSave, saving }) {
  const [form, setForm] = useState({});

  useEffect(() => {
    setForm({
      lifecycle_status: contract.lifecycle_status || 'rascunho',
      confidentiality_level: contract.confidentiality_level || 'interno',
      signature_method: contract.signature_method || 'govbr_gratuito',
      external_signature_url: contract.external_signature_url || '',
      start_date: contract.start_date || '',
      expiration_date: contract.expiration_date || '',
      auto_renew: contract.auto_renew === true,
      readjustment_index: contract.readjustment_index || 'nenhum',
    });
  }, [contract.id, contract.lifecycle_status, contract.confidentiality_level, contract.signature_method,
    contract.external_signature_url, contract.start_date, contract.expiration_date, contract.auto_renew,
    contract.readjustment_index]);

  const change = (field, value) => setForm((prev) => ({ ...prev, [field]: value }));

  return (
    <Card>
      <CardHeader className="pb-3"><CardTitle className="font-heading text-base">Ciclo de vida e assinatura</CardTitle></CardHeader>
      <CardContent className="space-y-3">
        <div className="space-y-1.5">
          <Label>Etapa (CLM)</Label>
          <Select value={form.lifecycle_status} onValueChange={(value) => change('lifecycle_status', value)}>
            <SelectTrigger><SelectValue /></SelectTrigger>
            <SelectContent>
              {LIFECYCLE_ORDER.map((status) => (
                <SelectItem key={status} value={status}>{LIFECYCLE[status].label}</SelectItem>
              ))}
            </SelectContent>
          </Select>
        </div>

        <div className="space-y-1.5">
          <Label>Confidencialidade</Label>
          <Select value={form.confidentiality_level} onValueChange={(value) => change('confidentiality_level', value)}>
            <SelectTrigger><SelectValue /></SelectTrigger>
            <SelectContent>
              {CONFIDENTIALITY_LEVELS.map((level) => (
                <SelectItem key={level} value={level} className="capitalize">{level}</SelectItem>
              ))}
            </SelectContent>
          </Select>
        </div>

        <div className="space-y-1.5">
          <Label>Forma de assinatura</Label>
          <Select value={form.signature_method} onValueChange={(value) => change('signature_method', value)}>
            <SelectTrigger><SelectValue /></SelectTrigger>
            <SelectContent>
              {SIGNATURE_METHODS.map((item) => (
                <SelectItem key={item.value} value={item.value}>{item.label}</SelectItem>
              ))}
            </SelectContent>
          </Select>
        </div>

        <div className="space-y-1.5">
          <Label>Link de assinatura externo</Label>
          <Input
            value={form.external_signature_url}
            onChange={(event) => change('external_signature_url', event.target.value)}
            placeholder="https://app.clicksign.com/..."
          />
        </div>

        <div className="grid grid-cols-2 gap-2">
          <div className="space-y-1.5">
            <Label>Início</Label>
            <Input type="date" value={form.start_date} onChange={(event) => change('start_date', event.target.value)} />
          </div>
          <div className="space-y-1.5">
            <Label>Vencimento</Label>
            <Input type="date" value={form.expiration_date} onChange={(event) => change('expiration_date', event.target.value)} />
          </div>
        </div>

        <div className="space-y-1.5">
          <Label>Índice de reajuste</Label>
          <Select value={form.readjustment_index} onValueChange={(value) => change('readjustment_index', value)}>
            <SelectTrigger><SelectValue /></SelectTrigger>
            <SelectContent>
              {READJUSTMENT_INDEXES.map((item) => (
                <SelectItem key={item.value} value={item.value}>{item.label}</SelectItem>
              ))}
            </SelectContent>
          </Select>
        </div>

        <div className="flex items-center gap-3">
          <Switch checked={form.auto_renew} onCheckedChange={(value) => change('auto_renew', value)} />
          <span className="text-sm text-muted-foreground">Renovação automática</span>
        </div>

        <Button className="w-full" onClick={() => onSave(form)} disabled={saving}>
          {saving ? <Loader2 className="h-4 w-4 mr-1.5 animate-spin" /> : <Save className="h-4 w-4 mr-1.5" />}
          Salvar dados do contrato
        </Button>
      </CardContent>
    </Card>
  );
}
