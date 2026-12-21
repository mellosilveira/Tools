import React, { useState, useRef } from 'react';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { Label } from '@/components/ui/label';
import { Textarea } from '@/components/ui/textarea';
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from '@/components/ui/select';
import { Switch } from '@/components/ui/switch';
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card';
import { Upload, X, FileUp, Loader2 } from 'lucide-react';
import { apiClient } from '@/api/entityClient';
import { useQuery } from '@tanstack/react-query';
import { toast } from 'sonner';
import ClientSelect from '@/components/documents/ClientSelect';
import CaseSelect from '@/components/documents/CaseSelect';

const categories = [
  { value: 'contrato', label: 'Contrato' },
  { value: 'procuração', label: 'Procuração' },
  { value: 'petição', label: 'Petição' },
  { value: 'parecer', label: 'Parecer' },
  { value: 'notificação', label: 'Notificação' },
  { value: 'certidão', label: 'Certidão' },
  { value: 'escritura', label: 'Escritura' },
  { value: 'acordo', label: 'Acordo' },
  { value: 'sentença', label: 'Sentença' },
  { value: 'recurso', label: 'Recurso' },
  { value: 'outro', label: 'Outro' },
];

const ALL_CONFIDENTIALITIES = [
  { value: 'público', label: 'Público' },
  { value: 'interno', label: 'Interno' },
  { value: 'confidencial', label: 'Confidencial' },
  { value: 'restrito', label: 'Restrito' },
];

const statuses = [
  { value: 'rascunho', label: 'Rascunho' },
  { value: 'em_revisão', label: 'Em Revisão' },
  { value: 'aprovado', label: 'Aprovado' },
  { value: 'arquivado', label: 'Arquivado' },
];

export default function DocumentForm({ document, onSubmit, onCancel, isSubmitting, isAdmin = false, allowedLevels, defaultClientId = '', defaultCaseId = '' }) {
  const availableConfidentialities = allowedLevels
    ? ALL_CONFIDENTIALITIES.filter(c => allowedLevels.includes(c.value))
    : ALL_CONFIDENTIALITIES;
  const [form, setForm] = useState({
    title: document?.title || '',
    description: document?.description || '',
    category: document?.category || '',
    confidentiality: document?.confidentiality || 'interno',
    status: document?.status || 'rascunho',
    client_id: document?.client_id || defaultClientId,
    case_id: document?.case_id || defaultCaseId,
    client_name: document?.client_name || '',
    case_number: document?.case_number || '',
    responsible: document?.responsible || '',
    expiry_date: document?.expiry_date || '',
    tags: document?.tags?.join(', ') || '',
    file_url: document?.file_url || '',
    file_name: document?.file_name || '',
    visible_to_client: document?.visible_to_client || false,
  });
  const [uploading, setUploading] = useState(false);
  const fileRef = useRef(null);

  const { data: clients = [] } = useQuery({
    queryKey: ['clients'],
    queryFn: () => apiClient.entities.Client.list('name', 300),
  });

  const { data: cases = [] } = useQuery({
    queryKey: ['cases'],
    queryFn: () => apiClient.entities.LegalCase.list('-created_date', 300),
  });

  const handleChange = (field, value) => {
    setForm(prev => ({ ...prev, [field]: value }));
  };

  const handleClientChange = (clientId) => {
    setForm(prev => {
      const currentCase = cases.find(c => c.id === prev.case_id);
      const keepCase = currentCase && (!clientId || currentCase.client_id === clientId);
      return {
        ...prev,
        client_id: clientId,
        client_name: clients.find(c => c.id === clientId)?.name || '',
        case_id: keepCase ? prev.case_id : '',
        case_number: keepCase ? prev.case_number : '',
      };
    });
  };

  const handleCaseChange = (caseId) => {
    const selected = cases.find(c => c.id === caseId);
    setForm(prev => ({
      ...prev,
      case_id: caseId,
      case_number: selected?.cnj_number || '',
      client_id: selected?.client_id || prev.client_id,
      client_name: selected?.client_name || prev.client_name,
    }));
  };

  const handleFileUpload = async (e) => {
    const file = e.target.files?.[0];
    if (!file) return;
    setUploading(true);
    try {
      const { file_uri } = await apiClient.integrations.Core.UploadPrivateFile({ file });
      setForm(prev => ({ ...prev, file_url: file_uri, file_name: file.name }));
      toast.success('Arquivo enviado com sucesso');
    } catch {
      toast.error('Erro ao enviar arquivo');
    } finally {
      setUploading(false);
    }
  };

  const handleSubmit = (e) => {
    e.preventDefault();
    if (!form.title || !form.category) {
      toast.error('Preencha os campos obrigatórios');
      return;
    }
    const data = {
      ...form,
      client_name: clients.find(c => c.id === form.client_id)?.name || form.client_name || '',
      case_number: cases.find(c => c.id === form.case_id)?.cnj_number || form.case_number || '',
      tags: form.tags ? form.tags.split(',').map(t => t.trim()).filter(Boolean) : [],
    };
    onSubmit(data);
  };

  return (
    <Card>
      <CardHeader className="pb-4">
        <CardTitle className="font-heading text-xl">
          {document ? 'Editar Documento' : 'Novo Documento'}
        </CardTitle>
      </CardHeader>
      <CardContent>
        <form onSubmit={handleSubmit} className="space-y-5">
          <div className="grid grid-cols-1 md:grid-cols-2 gap-4">
            <div className="space-y-2 md:col-span-2">
              <Label htmlFor="title">Título *</Label>
              <Input id="title" value={form.title} onChange={e => handleChange('title', e.target.value)} placeholder="Ex: Contrato de Prestação de Serviços" />
            </div>

            <div className="space-y-2 md:col-span-2">
              <Label htmlFor="description">Descrição</Label>
              <Textarea id="description" value={form.description} onChange={e => handleChange('description', e.target.value)} placeholder="Resumo do documento..." className="h-20" />
            </div>

            <div className="space-y-2">
              <Label>Categoria *</Label>
              <Select value={form.category} onValueChange={v => handleChange('category', v)}>
                <SelectTrigger><SelectValue placeholder="Selecione" /></SelectTrigger>
                <SelectContent>
                  {categories.map(c => <SelectItem key={c.value} value={c.value}>{c.label}</SelectItem>)}
                </SelectContent>
              </Select>
            </div>

            <div className="space-y-2">
              <Label>Confidencialidade *</Label>
              <Select value={form.confidentiality} onValueChange={v => handleChange('confidentiality', v)}>
                <SelectTrigger><SelectValue /></SelectTrigger>
                <SelectContent>
                  {availableConfidentialities.map(c => <SelectItem key={c.value} value={c.value}>{c.label}</SelectItem>)}
                </SelectContent>
              </Select>
            </div>

            {isAdmin && (
              <div className="space-y-2">
                <Label>Status</Label>
                <Select value={form.status} onValueChange={v => handleChange('status', v)}>
                  <SelectTrigger><SelectValue /></SelectTrigger>
                  <SelectContent>
                    {statuses.map(s => <SelectItem key={s.value} value={s.value}>{s.label}</SelectItem>)}
                  </SelectContent>
                </Select>
              </div>
            )}

            <div className="space-y-2">
              <Label>Cliente</Label>
              <ClientSelect value={form.client_id} onChange={handleClientChange} />
              {form.client_name && !form.client_id && (
                <p className="text-[11px] text-muted-foreground">Cliente anterior: {form.client_name}</p>
              )}
            </div>

            <div className="space-y-2">
              <Label>Processo / Caso</Label>
              <CaseSelect value={form.case_id} onChange={handleCaseChange} clientId={form.client_id} />
              {form.case_number && !form.case_id && (
                <p className="text-[11px] text-muted-foreground">Processo anterior: {form.case_number}</p>
              )}
            </div>

            <div className="space-y-2">
              <Label htmlFor="responsible">Responsável</Label>
              <Input id="responsible" value={form.responsible} onChange={e => handleChange('responsible', e.target.value)} placeholder="Advogado responsável" />
            </div>

            <div className="space-y-2">
              <Label htmlFor="expiry_date">Data de Validade</Label>
              <Input id="expiry_date" type="date" value={form.expiry_date} onChange={e => handleChange('expiry_date', e.target.value)} />
            </div>

            <div className="space-y-2">
              <Label htmlFor="tags">Tags (separadas por vírgula)</Label>
              <Input id="tags" value={form.tags} onChange={e => handleChange('tags', e.target.value)} placeholder="trabalhista, urgente, recurso" />
            </div>
          </div>

          {/* File Upload */}
          <div className="space-y-2">
            <Label>Arquivo</Label>
            <input ref={fileRef} type="file" className="hidden" onChange={handleFileUpload} accept=".pdf,.doc,.docx,.xls,.xlsx,.jpg,.png,.txt" />
            {form.file_url ? (
              <div className="flex items-center gap-3 p-3 bg-muted rounded-lg">
                <FileUp className="h-5 w-5 text-primary" />
                <span className="text-sm font-medium flex-1 truncate">{form.file_name}</span>
                <Button type="button" variant="ghost" size="icon" className="h-7 w-7" onClick={() => handleChange('file_url', '')}>
                  <X className="h-4 w-4" />
                </Button>
              </div>
            ) : (
              <Button type="button" variant="outline" className="w-full h-24 border-dashed" onClick={() => fileRef.current?.click()} disabled={uploading}>
                {uploading ? (
                  <><Loader2 className="h-5 w-5 mr-2 animate-spin" /> Enviando...</>
                ) : (
                  <><Upload className="h-5 w-5 mr-2" /> Clique para enviar arquivo</>
                )}
              </Button>
            )}
          </div>

          <div className="flex items-center justify-between gap-3 rounded-lg border p-3">
            <div>
              <p className="text-sm font-medium">Visível no Portal do Cliente</p>
              <p className="text-[11px] text-muted-foreground">
                Somente níveis público e interno podem ser liberados — confidencial e restrito nunca aparecem no portal.
              </p>
            </div>
            <Switch
              checked={form.visible_to_client}
              onCheckedChange={value => handleChange('visible_to_client', value)}
            />
          </div>

          <div className="flex justify-end gap-3 pt-2">
            {onCancel && (
              <Button type="button" variant="outline" onClick={onCancel}>Cancelar</Button>
            )}
            <Button type="submit" disabled={isSubmitting || uploading}>
              {isSubmitting ? <Loader2 className="h-4 w-4 mr-2 animate-spin" /> : null}
              {document ? 'Salvar Alterações' : 'Cadastrar Documento'}
            </Button>
          </div>
        </form>
      </CardContent>
    </Card>
  );
}
