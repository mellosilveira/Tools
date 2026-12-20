import React, { useEffect, useRef, useState } from 'react';
import { apiClient } from '@/api/entityClient';
import { Dialog, DialogContent, DialogHeader, DialogTitle, DialogDescription } from '@/components/ui/dialog';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { Label } from '@/components/ui/label';
import { Textarea } from '@/components/ui/textarea';
import { Switch } from '@/components/ui/switch';
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from '@/components/ui/select';
import { Loader2, Save } from 'lucide-react';
import { toast } from 'sonner';
import VariableChips from './VariableChips';
import { TEMPLATE_CATEGORIES } from '@/lib/minutas';

const EMPTY = { title: '', category: 'outro', practice_area: '', content: '', version: 1, active: true };

export default function TemplateFormDialog({ open, onClose, template, companyId, userId, onSaved }) {
  const [form, setForm] = useState(EMPTY);
  const [saving, setSaving] = useState(false);
  const contentRef = useRef(null);

  useEffect(() => {
    if (!open) return;
    setForm(template ? { ...EMPTY, ...template } : EMPTY);
  }, [open, template]);

  const change = (field, value) => setForm((prev) => ({ ...prev, [field]: value }));

  const insertVariable = (token) => {
    const node = contentRef.current;
    if (!node) {
      change('content', `${form.content}${token}`);
      return;
    }
    const start = node.selectionStart ?? form.content.length;
    const end = node.selectionEnd ?? form.content.length;
    const next = `${form.content.slice(0, start)}${token}${form.content.slice(end)}`;
    change('content', next);
    requestAnimationFrame(() => {
      node.focus();
      node.setSelectionRange(start + token.length, start + token.length);
    });
  };

  const handleSave = async () => {
    if (!form.title.trim()) {
      toast.error('Informe o título do modelo');
      return;
    }
    if (!form.content.trim()) {
      toast.error('Escreva o conteúdo do modelo');
      return;
    }
    setSaving(true);
    try {
      const payload = {
        company_id: companyId,
        title: form.title.trim(),
        category: form.category,
        practice_area: form.practice_area || '',
        content: form.content,
        version: Number(form.version) || 1,
        active: form.active !== false,
        updated_at: new Date().toISOString(),
      };
      const saved = template?.id
        ? await apiClient.entities.DocumentTemplate.update(template.id, payload)
        : await apiClient.entities.DocumentTemplate.create({ ...payload, created_by_user_id: userId || '' });
      toast.success(template?.id ? 'Modelo atualizado' : 'Modelo criado');
      onSaved?.(saved);
      onClose?.();
    } catch {
      toast.error('Não foi possível salvar o modelo');
    } finally {
      setSaving(false);
    }
  };

  return (
    <Dialog open={open} onOpenChange={(value) => !value && onClose?.()}>
      <DialogContent className="max-w-3xl max-h-[92vh] overflow-y-auto">
        <DialogHeader>
          <DialogTitle>{template?.id ? 'Editar modelo' : 'Novo modelo jurídico'}</DialogTitle>
          <DialogDescription>
            Use as variáveis para que os dados do cliente e do processo sejam preenchidos automaticamente.
          </DialogDescription>
        </DialogHeader>

        <div className="space-y-3">
          <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
            <div className="space-y-1.5 sm:col-span-2">
              <Label>Título *</Label>
              <Input value={form.title} onChange={(e) => change('title', e.target.value)} placeholder="Ex.: Contrato de honorários — modelo padrão" />
            </div>
            <div className="space-y-1.5">
              <Label>Categoria</Label>
              <Select value={form.category} onValueChange={(value) => change('category', value)}>
                <SelectTrigger><SelectValue /></SelectTrigger>
                <SelectContent>
                  {TEMPLATE_CATEGORIES.map((item) => (
                    <SelectItem key={item.value} value={item.value}>{item.label}</SelectItem>
                  ))}
                </SelectContent>
              </Select>
            </div>
            <div className="space-y-1.5">
              <Label>Área de atuação</Label>
              <Input value={form.practice_area} onChange={(e) => change('practice_area', e.target.value)} placeholder="Cível, Trabalhista..." />
            </div>
          </div>

          <div className="space-y-2">
            <Label>Variáveis dinâmicas (clique para inserir)</Label>
            <VariableChips onInsert={insertVariable} />
          </div>

          <div className="space-y-1.5">
            <Label>Conteúdo do modelo *</Label>
            <Textarea
              ref={contentRef}
              value={form.content}
              onChange={(e) => change('content', e.target.value)}
              placeholder="Texto do modelo com {{cliente.nome}}, {{processo.cnj}}..."
              className="min-h-[320px] font-mono text-xs leading-relaxed"
            />
          </div>

          <div className="flex items-center gap-3">
            <Switch checked={form.active !== false} onCheckedChange={(value) => change('active', value)} />
            <span className="text-sm text-muted-foreground">Modelo disponível para gerar minutas</span>
          </div>
        </div>

        <div className="flex justify-end gap-2 pt-2">
          <Button variant="outline" onClick={onClose}>Cancelar</Button>
          <Button onClick={handleSave} disabled={saving}>
            {saving ? <Loader2 className="h-4 w-4 mr-1.5 animate-spin" /> : <Save className="h-4 w-4 mr-1.5" />}
            Salvar modelo
          </Button>
        </div>
      </DialogContent>
    </Dialog>
  );
}
