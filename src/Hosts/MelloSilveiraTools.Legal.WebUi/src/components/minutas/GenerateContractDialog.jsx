import React, { useEffect, useState } from 'react';
import { apiClient } from '@/api/entityClient';
import { useQuery } from '@tanstack/react-query';
import { useNavigate } from 'react-router-dom';
import { Dialog, DialogContent, DialogHeader, DialogTitle, DialogDescription } from '@/components/ui/dialog';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { Label } from '@/components/ui/label';
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from '@/components/ui/select';
import { Loader2, FileSignature } from 'lucide-react';
import { toast } from 'sonner';
import ClientSelect from '@/components/documents/ClientSelect';
import CaseSelect from '@/components/documents/CaseSelect';
import { useAccessControl } from '@/hooks/useAccessControl';
import {
  DOC_TYPES, CONFIDENTIALITY_LEVELS, TEMPLATE_CATEGORIES,
  buildVariableContext, renderTemplate,
} from '@/lib/minutas';

const DOC_TYPE_BY_CATEGORY = {
  procuracao: 'procuracao',
  contrato_honorarios: 'contrato_honorarios',
  contrato_empresarial: 'contrato_cliente',
  peticao_inicial: 'minuta_processual',
  contestacao: 'minuta_processual',
  notificacao_extrajudicial: 'notificacao',
  hipossuficiencia: 'outro',
  parecer: 'outro',
  outro: 'outro',
};

const categoryLabel = (value) => TEMPLATE_CATEGORIES.find((item) => item.value === value)?.label || 'Modelo';

export default function GenerateContractDialog({ open, onClose, defaultClientId = '', defaultCaseId = '', defaultTemplateId = '' }) {
  const navigate = useNavigate();
  const { currentUser } = useAccessControl();
  const companyId = currentUser?.company_id || '';
  const [form, setForm] = useState({ templateId: '', title: '', docType: 'outro', clientId: '', caseId: '', confidentiality: 'interno' });
  const [saving, setSaving] = useState(false);

  const { data: templates = [] } = useQuery({
    queryKey: ['document-templates', companyId],
    queryFn: async () => {
      const page = await apiClient.entities.DocumentTemplate.filter(
        { company_id: companyId, active: true },
        { sort: '-updated_at', limit: 100 },
      );
      return page.items;
    },
    enabled: open && !!companyId,
  });

  const { data: client } = useQuery({
    queryKey: ['client', form.clientId],
    queryFn: async () => {
      const rows = await apiClient.entities.Client.filter({ id: form.clientId });
      return rows[0] || null;
    },
    enabled: open && !!form.clientId,
  });

  const { data: legalCase } = useQuery({
    queryKey: ['case-for-minuta', form.caseId],
    queryFn: async () => {
      const rows = await apiClient.entities.LegalCase.filter({ id: form.caseId });
      return rows[0] || null;
    },
    enabled: open && !!form.caseId,
  });

  useEffect(() => {
    if (!open) return;
    setForm({
      templateId: defaultTemplateId || '',
      title: '',
      docType: 'outro',
      clientId: defaultClientId || '',
      caseId: defaultCaseId || '',
      confidentiality: 'interno',
    });
  }, [open, defaultClientId, defaultCaseId, defaultTemplateId]);

  useEffect(() => {
    if (!open || !defaultTemplateId) return;
    const template = templates.find((item) => item.id === defaultTemplateId);
    if (!template) return;
    setForm((prev) => (prev.title ? prev : {
      ...prev,
      templateId: template.id,
      title: template.title,
      docType: DOC_TYPE_BY_CATEGORY[template.category] || prev.docType,
    }));
  }, [open, defaultTemplateId, templates]);

  const selectedTemplate = templates.find((item) => item.id === form.templateId);

  const handleTemplate = (templateId) => {
    const template = templates.find((item) => item.id === templateId);
    setForm((prev) => ({
      ...prev,
      templateId,
      title: prev.title || template?.title || '',
      docType: DOC_TYPE_BY_CATEGORY[template?.category] || prev.docType,
    }));
  };

  const handleGenerate = async () => {
    if (!form.clientId) {
      toast.error('Selecione o cliente da minuta');
      return;
    }
    if (!form.title.trim()) {
      toast.error('Informe o título da minuta');
      return;
    }
    setSaving(true);
    try {
      const context = buildVariableContext({
        client,
        legalCase,
        companyName: currentUser?.company_name || '',
      });
      const content = selectedTemplate
        ? renderTemplate(selectedTemplate.content, context)
        : '';
      const now = new Date().toISOString();
      const created = await apiClient.entities.ContractDocument.create({
        company_id: companyId,
        template_id: selectedTemplate?.id || '',
        template_title: selectedTemplate?.title || '',
        client_id: form.clientId,
        client_name: client?.name || '',
        case_id: form.caseId || '',
        case_title: legalCase?.title || '',
        title: form.title.trim(),
        doc_type: form.docType,
        rendered_content: content,
        version_number: 1,
        lifecycle_status: 'rascunho',
        confidentiality_level: form.confidentiality,
        signature_method: 'govbr_gratuito',
        readjustment_index: 'nenhum',
        responsible_user_id: currentUser?.id || '',
        responsible_name: currentUser?.full_name || '',
        created_at: now,
        updated_at: now,
      });
      toast.success('Minuta criada');
      onClose?.();
      navigate(`/minutas/${created.id}`);
    } catch {
      toast.error('Não foi possível criar a minuta');
    } finally {
      setSaving(false);
    }
  };

  return (
    <Dialog open={open} onOpenChange={(value) => !value && onClose?.()}>
      <DialogContent className="max-w-xl max-h-[92vh] overflow-y-auto">
        <DialogHeader>
          <DialogTitle>Gerar minuta / contrato</DialogTitle>
          <DialogDescription>
            Escolha um modelo da biblioteca para preencher cliente e processo automaticamente — ou crie em branco.
          </DialogDescription>
        </DialogHeader>

        <div className="space-y-3">
          <div className="space-y-1.5">
            <Label>Modelo</Label>
            <Select value={form.templateId} onValueChange={handleTemplate}>
              <SelectTrigger><SelectValue placeholder="Selecione um modelo (opcional)" /></SelectTrigger>
              <SelectContent>
                {templates.length === 0 && (
                  <SelectItem value="__none" disabled>Nenhum modelo cadastrado</SelectItem>
                )}
                {templates.map((template) => (
                  <SelectItem key={template.id} value={template.id}>{template.title}</SelectItem>
                ))}
              </SelectContent>
            </Select>
            {selectedTemplate && (
              <p className="text-[11px] text-muted-foreground">
                {categoryLabel(selectedTemplate.category)}{selectedTemplate.practice_area ? ` · ${selectedTemplate.practice_area}` : ''} · versão {selectedTemplate.version || 1}
              </p>
            )}
          </div>

          <div className="space-y-1.5">
            <Label>Cliente *</Label>
            <ClientSelect value={form.clientId} onChange={(value) => setForm((prev) => ({ ...prev, clientId: value, caseId: '' }))} />
          </div>

          <div className="space-y-1.5">
            <Label>Processo (opcional)</Label>
            <CaseSelect
              value={form.caseId}
              onChange={(value) => setForm((prev) => ({ ...prev, caseId: value }))}
              clientId={form.clientId}
            />
          </div>

          <div className="space-y-1.5">
            <Label>Título da minuta *</Label>
            <Input
              value={form.title}
              onChange={(e) => setForm((prev) => ({ ...prev, title: e.target.value }))}
              placeholder="Ex.: Contrato de honorários — João da Silva"
            />
          </div>

          <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
            <div className="space-y-1.5">
              <Label>Tipo</Label>
              <Select value={form.docType} onValueChange={(value) => setForm((prev) => ({ ...prev, docType: value }))}>
                <SelectTrigger><SelectValue /></SelectTrigger>
                <SelectContent>
                  {DOC_TYPES.map((item) => (
                    <SelectItem key={item.value} value={item.value}>{item.label}</SelectItem>
                  ))}
                </SelectContent>
              </Select>
            </div>
            <div className="space-y-1.5">
              <Label>Confidencialidade</Label>
              <Select value={form.confidentiality} onValueChange={(value) => setForm((prev) => ({ ...prev, confidentiality: value }))}>
                <SelectTrigger><SelectValue /></SelectTrigger>
                <SelectContent>
                  {CONFIDENTIALITY_LEVELS.map((level) => (
                    <SelectItem key={level} value={level} className="capitalize">{level}</SelectItem>
                  ))}
                </SelectContent>
              </Select>
            </div>
          </div>
        </div>

        <div className="flex justify-end gap-2 pt-2">
          <Button variant="outline" onClick={onClose}>Cancelar</Button>
          <Button onClick={handleGenerate} disabled={saving}>
            {saving ? <Loader2 className="h-4 w-4 mr-1.5 animate-spin" /> : <FileSignature className="h-4 w-4 mr-1.5" />}
            Gerar minuta
          </Button>
        </div>
      </DialogContent>
    </Dialog>
  );
}
