import React, { useState } from 'react';
import { apiClient } from '@/api/entityClient';
import { useQuery, useQueryClient } from '@tanstack/react-query';
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { Label } from '@/components/ui/label';
import { KeyRound, Loader2, Save } from 'lucide-react';
import { toast } from 'sonner';

export default function DatajudKeyCard({ user }) {
  const queryClient = useQueryClient();
  const [apiKey, setApiKey] = useState('');
  const [saving, setSaving] = useState(false);

  const { data: setting } = useQuery({
    queryKey: ['integration-setting', user?.company_id],
    queryFn: async () => {
      const records = await apiClient.entities.IntegrationSetting.list('-created_date', 1);
      return records[0] || null;
    },
    enabled: !!user,
  });

  const handleSave = async () => {
    if (!apiKey.trim()) {
      toast.error('Cole a chave pública do DataJud');
      return;
    }
    setSaving(true);
    try {
      const payload = {
        company_id: user?.company_id || '',
        datajud_api_key: apiKey.trim(),
        updated_by_name: user?.full_name || user?.email || '',
      };
      if (setting?.id) {
        await apiClient.entities.IntegrationSetting.update(setting.id, payload);
      } else {
        await apiClient.entities.IntegrationSetting.create(payload);
      }
      queryClient.invalidateQueries({ queryKey: ['integration-setting'] });
      setApiKey('');
      toast.success('Chave do DataJud atualizada');
    } catch {
      toast.error('Não foi possível salvar a chave do DataJud');
    } finally {
      setSaving(false);
    }
  };

  return (
    <Card>
      <CardHeader>
        <CardTitle className="text-base flex items-center gap-2">
          <KeyRound className="h-4 w-4" /> Integrações oficiais
        </CardTitle>
        <CardDescription>
          Chave de API pública do DataJud/CNJ. Quando vazia, o sistema usa a chave pública oficial divulgada pelo CNJ.
        </CardDescription>
      </CardHeader>
      <CardContent className="space-y-3">
        <div className="space-y-1.5">
          <Label htmlFor="datajud-key">Chave do DataJud</Label>
          <Input
            id="datajud-key"
            type="password"
            value={apiKey}
            onChange={e => setApiKey(e.target.value)}
            placeholder="Authorization: APIKey ..."
            autoComplete="off"
          />
          <p className="text-[11px] text-muted-foreground">
            {setting?.datajud_api_key
              ? `Chave personalizada cadastrada${setting.updated_by_name ? ` por ${setting.updated_by_name}` : ''}.`
              : 'Usando a chave pública padrão do CNJ.'}
          </p>
        </div>
        <Button size="sm" onClick={handleSave} disabled={saving}>
          {saving ? <Loader2 className="h-4 w-4 mr-2 animate-spin" /> : <Save className="h-4 w-4 mr-2" />}
          Salvar chave
        </Button>
      </CardContent>
    </Card>
  );
}
