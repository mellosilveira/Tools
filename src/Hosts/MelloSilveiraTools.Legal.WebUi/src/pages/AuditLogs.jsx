import React, { useState } from 'react';
import { apiClient } from '@/api/entityClient';
import { useQuery } from '@tanstack/react-query';
import { useAccessControl } from '@/hooks/useAccessControl';
import { Navigate } from 'react-router-dom';
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card';
import { Badge } from '@/components/ui/badge';
import { Input } from '@/components/ui/input';
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from '@/components/ui/select';
import { format } from 'date-fns';
import { ptBR } from 'date-fns/locale';
import { Eye, Download, Shield, ShieldAlert, ShieldCheck, Search, Loader2, ClipboardList, CircleCheck, Receipt, Sparkles, Upload, FileCheck2 } from 'lucide-react';
import { Skeleton } from '@/components/ui/skeleton';
import BackHeader from '@/components/layout/BackHeader';

const confidentialityConfig = {
  confidencial: { label: 'Confidencial', className: 'bg-amber-100 text-amber-700 border-amber-200' },
  restrito:     { label: 'Restrito',     className: 'bg-red-100 text-red-700 border-red-200' },
};

const actionConfig = {
  'visualização': { icon: Eye,      label: 'Visualização', className: 'bg-blue-100 text-blue-700' },
  'download':     { icon: Download, label: 'Download',     className: 'bg-purple-100 text-purple-700' },
  'cumprimento_prazo': { icon: ShieldCheck, label: 'Cumprimento de prazo', className: 'bg-emerald-100 text-emerald-700' },
  'baixa_financeira': { icon: CircleCheck, label: 'Baixa financeira', className: 'bg-teal-100 text-teal-700' },
  'faturamento_horas': { icon: Receipt, label: 'Faturamento de horas', className: 'bg-indigo-100 text-indigo-700' },
  'uso_ia': { icon: Sparkles, label: 'Uso de IA', className: 'bg-sky-100 text-sky-700' },
  'envio_cliente': { icon: Upload, label: 'Envio pelo cliente (Portal)', className: 'bg-cyan-100 text-cyan-700' },
  'arquivamento_contrato': { icon: FileCheck2, label: 'Contrato assinado arquivado', className: 'bg-emerald-100 text-emerald-700' },
};

export default function AuditLogs() {
  const { canManageProfessionalContent, isLoading: loadingAccess } = useAccessControl();
  const [search, setSearch] = useState('');
  const [filterAction, setFilterAction] = useState('all');
  const [filterLevel, setFilterLevel] = useState('all');

  const { data: logs = [], isLoading } = useQuery({
    queryKey: ['audit-logs'],
    queryFn: () => apiClient.entities.AuditLog.list('-created_date', 500),
  });

  if (loadingAccess) return null;
  if (!canManageProfessionalContent) return <Navigate to="/" replace />;

  const filtered = logs.filter(log => {
    const matchSearch = !search || 
      log.document_title?.toLowerCase().includes(search.toLowerCase()) ||
      log.user_name?.toLowerCase().includes(search.toLowerCase()) ||
      log.user_email?.toLowerCase().includes(search.toLowerCase());
    const matchAction = filterAction === 'all' || log.action === filterAction;
    const matchLevel = filterLevel === 'all' || log.document_confidentiality === filterLevel;
    return matchSearch && matchAction && matchLevel;
  });

  const stats = {
    total: logs.length,
    views: logs.filter(l => l.action === 'visualização').length,
    downloads: logs.filter(l => l.action === 'download').length,
    restrito: logs.filter(l => l.document_confidentiality === 'restrito').length,
  };

  return (
    <div className="space-y-6 max-w-5xl">
      <BackHeader title="Auditoria" backPath="/" />
      <div>
        <h1 className="font-heading text-2xl font-bold">Log de Auditoria</h1>
        <p className="text-sm text-muted-foreground mt-1">Registros de acesso a documentos confidenciais e restritos, e cumprimento de prazos</p>
      </div>

      {/* Stats */}
      <div className="grid grid-cols-2 md:grid-cols-4 gap-3">
        {[
          { label: 'Total de eventos', value: stats.total, icon: ClipboardList, color: 'text-primary' },
          { label: 'Visualizações', value: stats.views, icon: Eye, color: 'text-blue-600' },
          { label: 'Downloads', value: stats.downloads, icon: Download, color: 'text-purple-600' },
          { label: 'Acesso restrito', value: stats.restrito, icon: ShieldAlert, color: 'text-red-600' },
        ].map(({ label, value, icon: Icon, color }) => (
          <Card key={label} className="p-4">
            <div className="flex items-center gap-2 mb-1">
              <Icon className={`h-4 w-4 ${color}`} />
              <span className="text-2xl font-bold font-heading">{value}</span>
            </div>
            <p className="text-xs text-muted-foreground">{label}</p>
          </Card>
        ))}
      </div>

      {/* Filters */}
      <div className="flex flex-wrap gap-3">
        <div className="relative flex-1 min-w-48">
          <Search className="absolute left-3 top-1/2 -translate-y-1/2 h-4 w-4 text-muted-foreground" />
          <Input className="pl-9" placeholder="Buscar por documento ou usuário..." value={search} onChange={e => setSearch(e.target.value)} />
        </div>
        <Select value={filterAction} onValueChange={setFilterAction}>
          <SelectTrigger className="w-40">
            <SelectValue placeholder="Ação" />
          </SelectTrigger>
          <SelectContent>
            <SelectItem value="all">Todas as ações</SelectItem>
            <SelectItem value="visualização">Visualização</SelectItem>
            <SelectItem value="download">Download</SelectItem>
            <SelectItem value="cumprimento_prazo">Cumprimento de prazo</SelectItem>
            <SelectItem value="baixa_financeira">Baixa financeira</SelectItem>
            <SelectItem value="faturamento_horas">Faturamento de horas</SelectItem>
            <SelectItem value="uso_ia">Uso de IA</SelectItem>
            <SelectItem value="envio_cliente">Envio pelo cliente (Portal)</SelectItem>
            <SelectItem value="arquivamento_contrato">Contrato assinado arquivado</SelectItem>
          </SelectContent>
        </Select>
        <Select value={filterLevel} onValueChange={setFilterLevel}>
          <SelectTrigger className="w-40">
            <SelectValue placeholder="Nível" />
          </SelectTrigger>
          <SelectContent>
            <SelectItem value="all">Todos os níveis</SelectItem>
            <SelectItem value="confidencial">Confidencial</SelectItem>
            <SelectItem value="restrito">Restrito</SelectItem>
          </SelectContent>
        </Select>
      </div>

      {/* Log Table */}
      <Card>
        <CardHeader className="pb-3">
          <CardTitle className="text-base">
            {filtered.length} registro{filtered.length !== 1 ? 's' : ''}
          </CardTitle>
        </CardHeader>
        <CardContent className="p-0">
          {isLoading ? (
            <div className="p-6 space-y-3">
              {[...Array(5)].map((_, i) => <Skeleton key={i} className="h-14 w-full" />)}
            </div>
          ) : filtered.length === 0 ? (
            <div className="py-16 text-center">
              <ClipboardList className="h-10 w-10 text-muted-foreground/20 mx-auto mb-2" />
              <p className="text-sm text-muted-foreground">Nenhum registro encontrado</p>
            </div>
          ) : (
            <div className="divide-y divide-border">
              {filtered.map(log => {
                const action = actionConfig[log.action] || actionConfig['visualização'];
                const conf = confidentialityConfig[log.document_confidentiality];
                const ActionIcon = action.icon;
                return (
                  <div key={log.id} className="flex items-center gap-4 px-6 py-3.5 hover:bg-muted/30 transition-colors">
                    {/* Action badge */}
                    <div className={`flex items-center gap-1.5 px-2.5 py-1 rounded-full text-xs font-medium flex-shrink-0 ${action.className}`}>
                      <ActionIcon className="h-3 w-3" />
                      {action.label}
                    </div>

                    {/* Document info */}
                    <div className="flex-1 min-w-0">
                      <p className="text-sm font-medium truncate">{log.document_title}</p>
                      <p className="text-xs text-muted-foreground">
                        por <span className="font-medium">{log.user_name || log.user_email || 'Usuário desconhecido'}</span>
                        {log.user_email && log.user_name && <span className="opacity-60"> · {log.user_email}</span>}
                      </p>
                    </div>

                    {/* Confidentiality */}
                    {conf && (
                      <Badge variant="outline" className={`text-xs flex-shrink-0 ${conf.className}`}>
                        {conf.label}
                      </Badge>
                    )}

                    {/* Date */}
                    <div className="text-xs text-muted-foreground flex-shrink-0 text-right">
                      <p>{format(new Date(log.created_date), "dd/MM/yyyy", { locale: ptBR })}</p>
                      <p className="opacity-70">{format(new Date(log.created_date), "HH:mm:ss")}</p>
                    </div>
                  </div>
                );
              })}
            </div>
          )}
        </CardContent>
      </Card>
    </div>
  );
}
