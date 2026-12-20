import React, { useState } from 'react';
import { apiClient } from '@/api/entityClient';
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card';
import { Button } from '@/components/ui/button';
import { Checkbox } from '@/components/ui/checkbox';
import { Label } from '@/components/ui/label';
import { DatabaseBackup, Download, FileJson, FileSpreadsheet, Loader2, ShieldCheck } from 'lucide-react';
import { toast } from 'sonner';

const MODULES = [
  { key: 'Client', label: 'Clientes' },
  { key: 'LegalCase', label: 'Processos e casos' },
  { key: 'LegalDeadline', label: 'Prazos e audiências' },
  { key: 'CaseTask', label: 'Tarefas e checklists' },
  { key: 'Document', label: 'Documentos (metadados)' },
  { key: 'ContractDocument', label: 'Minutas e contratos' },
  { key: 'DocumentTemplate', label: 'Modelos de minuta' },
  { key: 'FeeAgreement', label: 'Contratos de honorários' },
  { key: 'FinancialTransaction', label: 'Lançamentos financeiros' },
  { key: 'TimeEntry', label: 'Horas trabalhadas' },
  { key: 'LegalLead', label: 'Leads (CRM)' },
  { key: 'OfficialPublication', label: 'Publicações oficiais' },
  { key: 'CaseMovement', label: 'Andamentos processuais' },
  { key: 'Question', label: 'Banco de questões' },
  { key: 'QuestionOption', label: 'Alternativas das questões' },
  { key: 'QuestionAnswer', label: 'Gabaritos discursivos' },
  { key: 'ExamContest', label: 'Provas e concursos' },
  { key: 'StudyTrail', label: 'Trilhas de estudo' },
];

const ALL_KEYS = MODULES.map(module => module.key);

async function fetchAll(entityKey, companyId) {
  const entity = apiClient.entities[entityKey];
  const rows = [];
  let cursor;
  for (let page = 0; page < 40; page += 1) {
    const result = await entity.filter({ company_id: companyId }, { limit: 500, cursor });
    const items = result?.items || [];
    rows.push(...items);
    if (!result?.has_more || !result?.next_cursor) break;
    cursor = result.next_cursor;
  }
  return rows;
}

function toCsv(rows) {
  if (!rows.length) return '';
  const headers = Array.from(rows.reduce((keys, row) => {
    Object.keys(row).forEach(key => keys.add(key));
    return keys;
  }, new Set()));
  const escape = (value) => {
    if (value === null || value === undefined) return '';
    const text = typeof value === 'object' ? JSON.stringify(value) : String(value);
    return `"${text.replace(/"/g, '""')}"`;
  };
  return [headers.join(','), ...rows.map(row => headers.map(header => escape(row[header])).join(','))].join('\n');
}

function download(content, filename, mime) {
  const blob = new Blob([content], { type: mime });
  const url = URL.createObjectURL(blob);
  const link = document.createElement('a');
  link.href = url;
  link.download = filename;
  document.body.appendChild(link);
  link.click();
  document.body.removeChild(link);
  URL.revokeObjectURL(url);
}

const stamp = () => new Date().toISOString().slice(0, 10);

export default function DataExportCard({ user }) {
  const [selected, setSelected] = useState(ALL_KEYS);
  const [busy, setBusy] = useState('');
  const companyId = user?.company_id || user?.data?.company_id || '';

  const toggle = (key) => {
    setSelected(prev => (prev.includes(key) ? prev.filter(item => item !== key) : [...prev, key]));
  };

  const exportJson = async () => {
    if (!selected.length) {
      toast.error('Selecione ao menos um módulo.');
      return;
    }
    setBusy('json');
    try {
      const modules = {};
      for (const key of selected) {
        modules[key] = await fetchAll(key, companyId);
      }
      const payload = {
        exported_at: new Date().toISOString(),
        company_id: companyId,
        modules,
      };
      download(JSON.stringify(payload, null, 2), `jurisvault-backup-${stamp()}.json`, 'application/json');
      toast.success('Backup JSON gerado');
    } catch (error) {
      toast.error(error?.message || 'Não foi possível gerar o backup.');
    } finally {
      setBusy('');
    }
  };

  const exportCsv = async (key) => {
    setBusy(key);
    try {
      const rows = await fetchAll(key, companyId);
      download(toCsv(rows), `jurisvault-${key.toLowerCase()}-${stamp()}.csv`, 'text/csv;charset=utf-8;');
      toast.success(`${rows.length} registro(s) exportados`);
    } catch (error) {
      toast.error(error?.message || 'Não foi possível exportar este módulo.');
    } finally {
      setBusy('');
    }
  };

  return (
    <div className="space-y-6">
      <Card>
        <CardHeader>
          <CardTitle className="text-base flex items-center gap-2">
            <DatabaseBackup className="h-4 w-4" /> Exportar Dados / Backup
          </CardTitle>
          <CardDescription>
            Portabilidade total: baixe os registros da sua empresa em JSON completo ou CSV por módulo,
            a qualquer momento. Nenhum dado sai da sua empresa — a exportação respeita o isolamento por empresa.
          </CardDescription>
        </CardHeader>
        <CardContent className="space-y-4">
          <div className="flex flex-wrap items-center gap-2">
            <Button size="sm" variant="outline" onClick={() => setSelected(ALL_KEYS)}>Selecionar todos</Button>
            <Button size="sm" variant="ghost" onClick={() => setSelected([])}>Limpar seleção</Button>
            <span className="text-xs text-muted-foreground">{selected.length} de {MODULES.length} módulos</span>
          </div>

          <div className="grid grid-cols-1 sm:grid-cols-2 gap-2">
            {MODULES.map(module => (
              <div key={module.key} className="flex items-center gap-2">
                <Checkbox
                  id={`export-${module.key}`}
                  checked={selected.includes(module.key)}
                  onCheckedChange={() => toggle(module.key)}
                />
                <Label htmlFor={`export-${module.key}`} className="text-sm font-normal cursor-pointer">
                  {module.label}
                </Label>
              </div>
            ))}
          </div>

          <div className="flex flex-wrap gap-2 pt-2 border-t">
            <Button onClick={exportJson} disabled={Boolean(busy)}>
              {busy === 'json'
                ? <><Loader2 className="h-4 w-4 mr-2 animate-spin" /> Gerando...</>
                : <><FileJson className="h-4 w-4 mr-2" /> Baixar JSON completo</>}
            </Button>
          </div>

          <div className="space-y-2">
            <p className="text-xs font-medium text-muted-foreground flex items-center gap-1">
              <FileSpreadsheet className="h-3.5 w-3.5" /> CSV por módulo
            </p>
            <div className="grid grid-cols-1 sm:grid-cols-2 gap-2">
              {MODULES.map(module => (
                <Button
                  key={module.key}
                  size="sm"
                  variant="outline"
                  className="justify-start"
                  onClick={() => exportCsv(module.key)}
                  disabled={Boolean(busy)}
                >
                  {busy === module.key
                    ? <Loader2 className="h-3.5 w-3.5 mr-2 animate-spin" />
                    : <Download className="h-3.5 w-3.5 mr-2" />}
                  {module.label}
                </Button>
              ))}
            </div>
          </div>

          <p className="text-[11px] text-muted-foreground flex items-start gap-1.5 pt-2 border-t">
            <ShieldCheck className="h-3.5 w-3.5 mt-0.5 flex-shrink-0" />
            Os arquivos de documentos permanecem no armazenamento privado; a exportação traz os metadados
            e os caminhos de referência (file_uri) para você solicitar os arquivos quando precisar.
          </p>
        </CardContent>
      </Card>
    </div>
  );
}
