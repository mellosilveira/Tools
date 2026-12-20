import React, { useEffect, useState } from 'react';
import { apiClient } from '@/api/entityClient';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { Label } from '@/components/ui/label';
import { Switch } from '@/components/ui/switch';
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from '@/components/ui/select';
import { Loader2, Save, PlugZap } from 'lucide-react';
import { toast } from 'sonner';
import {
  AI_PROVIDERS, PROVIDER_BY_VALUE, CONFIDENTIALITY_LEVELS, CONFIDENTIALITY_LABELS,
} from '@/lib/aiProviders';

const buildForm = (config) => ({
  provider: config?.provider || 'gemini',
  model_name: config?.model_name || PROVIDER_BY_VALUE.gemini.defaultModel,
  api_key: '',
  custom_base_url: config?.custom_base_url || '',
  max_allowed_confidentiality: config?.max_allowed_confidentiality || 'confidencial',
  mask_pii_before_send: config?.mask_pii_before_send !== false,
  active: config?.active !== false,
});

export default function AiProviderForm({ config, onSaved }) {
  const [form, setForm] = useState(() => buildForm(config));
  const [saving, setSaving] = useState(false);
  const [testing, setTesting] = useState(false);

  useEffect(() => {
    setForm(buildForm(config));
  }, [config]);

  const providerMeta = PROVIDER_BY_VALUE[form.provider] || {};
  const maskedKey = config?.api_key_last4 ? `••••${config.api_key_last4}` : '';

  const handleProviderChange = (value) => {
    const meta = PROVIDER_BY_VALUE[value];
    setForm((prev) => ({
      ...prev,
      provider: value,
      model_name: meta?.defaultModel || prev.model_name,
    }));
  };

  const handleSave = async () => {
    setSaving(true);
    try {
      const response = await apiClient.functions.invoke('aiGateway', { task_type: 'save', config: form });
      const data = response.data || {};
      if (!data.ok) {
        toast.error(data.error || 'Não foi possível salvar a configuração.');
        return;
      }
      toast.success('Configuração de IA salva');
      setForm((prev) => ({ ...prev, api_key: '' }));
      onSaved?.();
    } catch (error) {
      toast.error(error?.response?.data?.error || 'Não foi possível salvar a configuração.');
    } finally {
      setSaving(false);
    }
  };

  const handleTest = async () => {
    setTesting(true);
    try {
      const response = await apiClient.functions.invoke('aiGateway', { task_type: 'test' });
      const data = response.data || {};
      if (!data.ok) {
        toast.error(data.error || 'A conexão falhou.');
        return;
      }
      toast.success(`Conexão OK · ${data.latency_ms}ms · ${data.model_name}`);
    } catch (error) {
      toast.error(error?.response?.data?.error || 'A conexão falhou.');
    } finally {
      setTesting(false);
    }
  };

  return (
    <div className="space-y-4">
      <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
        <div className="space-y-1.5">
          <Label>Provedor</Label>
          <Select value={form.provider} onValueChange={handleProviderChange}>
            <SelectTrigger><SelectValue /></SelectTrigger>
            <SelectContent>
              {AI_PROVIDERS.map((item) => (
                <SelectItem key={item.value} value={item.value}>{item.label}</SelectItem>
              ))}
            </SelectContent>
          </Select>
        </div>

        <div className="space-y-1.5">
          <Label>Modelo</Label>
          <Input
            value={form.model_name}
            onChange={(e) => setForm((prev) => ({ ...prev, model_name: e.target.value }))}
            placeholder={providerMeta.defaultModel}
          />
          <p className="text-[10px] text-muted-foreground">
            Editável livremente · sugestão: {providerMeta.defaultModel}
          </p>
        </div>
      </div>

      {form.provider === 'custom_openai_compatible' && (
        <div className="space-y-1.5">
          <Label>URL base do servidor *</Label>
          <Input
            value={form.custom_base_url}
            onChange={(e) => setForm((prev) => ({ ...prev, custom_base_url: e.target.value }))}
            placeholder="http://localhost:11434/v1 ou https://seu-endpoint/v1"
          />
          <p className="text-[10px] text-muted-foreground">O gateway chamará {'{URL base}'}/chat/completions.</p>
        </div>
      )}

      <div className="space-y-1.5">
        <Label>Chave de API {maskedKey ? '' : '*'}</Label>
        <Input
          type="password"
          autoComplete="new-password"
          value={form.api_key}
          onChange={(e) => setForm((prev) => ({ ...prev, api_key: e.target.value }))}
          placeholder={maskedKey ? `Chave atual ${maskedKey} — deixe em branco para manter` : 'Cole aqui a chave do provedor'}
        />
        <p className="text-[10px] text-muted-foreground">
          A chave fica no servidor e nunca é devolvida ao navegador — apenas os últimos dígitos são exibidos.
        </p>
      </div>

      <div className="space-y-1.5">
        <Label>Sigilo máximo enviado à IA externa</Label>
        <Select
          value={form.max_allowed_confidentiality}
          onValueChange={(value) => setForm((prev) => ({ ...prev, max_allowed_confidentiality: value }))}
        >
          <SelectTrigger><SelectValue /></SelectTrigger>
          <SelectContent>
            {CONFIDENTIALITY_LEVELS.map((level) => (
              <SelectItem key={level} value={level}>{CONFIDENTIALITY_LABELS[level]}</SelectItem>
            ))}
          </SelectContent>
        </Select>
        <p className="text-[10px] text-muted-foreground">
          Conteúdo acima deste nível é bloqueado no servidor antes de qualquer envio.
        </p>
      </div>

      <div className="space-y-3 rounded-lg border p-3">
        <div className="flex items-start justify-between gap-3">
          <div>
            <p className="text-sm font-medium">Mascarar CPF, CNPJ e e-mails</p>
            <p className="text-[11px] text-muted-foreground">Substitui por [CPF_1], [CNPJ_1], [EMAIL_1] antes do envio.</p>
          </div>
          <Switch
            checked={form.mask_pii_before_send}
            onCheckedChange={(value) => setForm((prev) => ({ ...prev, mask_pii_before_send: value }))}
          />
        </div>
        <div className="flex items-start justify-between gap-3">
          <div>
            <p className="text-sm font-medium">IA ativa para o escritório</p>
            <p className="text-[11px] text-muted-foreground">Desligue para suspender todo uso de IA sem apagar a chave.</p>
          </div>
          <Switch
            checked={form.active}
            onCheckedChange={(value) => setForm((prev) => ({ ...prev, active: value }))}
          />
        </div>
      </div>

      <div className="flex flex-wrap gap-2">
        <Button onClick={handleSave} disabled={saving}>
          {saving ? <Loader2 className="h-4 w-4 mr-1.5 animate-spin" /> : <Save className="h-4 w-4 mr-1.5" />}
          Salvar configuração
        </Button>
        <Button variant="outline" onClick={handleTest} disabled={testing || !config?.configured}>
          {testing ? <Loader2 className="h-4 w-4 mr-1.5 animate-spin" /> : <PlugZap className="h-4 w-4 mr-1.5" />}
          Testar conexão
        </Button>
      </div>
      {!config?.configured && (
        <p className="text-[11px] text-muted-foreground">Salve a chave antes de testar a conexão.</p>
      )}
    </div>
  );
}
