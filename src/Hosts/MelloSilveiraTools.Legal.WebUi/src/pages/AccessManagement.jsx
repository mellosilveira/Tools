import React, { useState } from 'react';
import { apiClient } from '@/api/entityClient';
import { useQuery, useMutation, useQueryClient } from '@tanstack/react-query';
import { useAccessControl } from '@/hooks/useAccessControl';
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { Label } from '@/components/ui/label';
import { Checkbox } from '@/components/ui/checkbox';
import { Badge } from '@/components/ui/badge';
import { Separator } from '@/components/ui/separator';
import {
  Dialog, DialogContent, DialogHeader, DialogTitle, DialogFooter
} from '@/components/ui/dialog';
import {
  ShieldAlert, Shield, ShieldCheck, Eye, Pencil, Trash2,
  UserPlus, Users, Lock, Loader2, ShieldOff
} from 'lucide-react';
import { toast } from 'sonner';
import AccessLevelBadge from '@/components/access/AccessLevelBadge';
import BackHeader from '@/components/layout/BackHeader';
import { Navigate } from 'react-router-dom';

const LEVELS = [
  { value: 'público',      label: 'Público',      icon: Eye,         desc: 'Documentos sem restrição', color: 'text-emerald-600' },
  { value: 'interno',      label: 'Interno',      icon: ShieldCheck, desc: 'Uso interno do escritório', color: 'text-blue-600' },
  { value: 'confidencial', label: 'Confidencial', icon: Shield,      desc: 'Informações sensíveis',    color: 'text-amber-600' },
  { value: 'restrito',     label: 'Restrito',     icon: ShieldAlert, desc: 'Máximo sigilo',            color: 'text-red-600' },
];

function UserAccessRow({ record, onEdit, onDelete }) {
  return (
    <div className="flex items-center gap-4 py-4">
      <div className="h-9 w-9 rounded-full bg-primary/10 flex items-center justify-center flex-shrink-0">
        <span className="text-sm font-semibold text-primary">
          {(record.user_name || record.user_email || '?')[0].toUpperCase()}
        </span>
      </div>
      <div className="flex-1 min-w-0">
        <p className="font-medium text-sm">{record.user_name || '—'}</p>
        <p className="text-xs text-muted-foreground truncate">{record.user_email || record.user_id}</p>
      </div>
      <div className="flex flex-wrap gap-1.5">
        {record.access_levels?.map(level => (
          <AccessLevelBadge key={level} level={level} />
        ))}
      </div>
      <div className="flex gap-1 flex-shrink-0">
        <Button variant="ghost" size="icon" className="h-8 w-8" onClick={() => onEdit(record)}>
          <Pencil className="h-3.5 w-3.5" />
        </Button>
        {onDelete && (
          <Button variant="ghost" size="icon" className="h-8 w-8 text-destructive hover:text-destructive" onClick={() => onDelete(record)}>
            <Trash2 className="h-3.5 w-3.5" />
          </Button>
        )}
      </div>
    </div>
  );
}

export default function AccessManagement() {
  const queryClient = useQueryClient();
  const { canManageProfessionalContent, isAdmin, currentUser, isLoading: loadingAccess } = useAccessControl();
  const [dialogOpen, setDialogOpen] = useState(false);
  const [editing, setEditing] = useState(null);
  const [form, setForm] = useState({ user_id: '', user_email: '', user_name: '', access_levels: ['público', 'interno'], notes: '' });

  const { data: accessRecords = [], isLoading } = useQuery({
    queryKey: ['all-access'],
    queryFn: () => apiClient.entities.UserAccessLevel.list('-created_date', 100),
  });

  const { data: allUsers = [] } = useQuery({
    queryKey: ['users'],
    queryFn: () => apiClient.entities.User.list(),
  });

  const createMutation = useMutation({
    mutationFn: async (data) => {
      const result = await apiClient.entities.UserAccessLevel.create(data);
      if (isAdmin) await apiClient.functions.invoke('setUserAccess', { user_id: data.user_id, allowed_levels: data.access_levels });
      return result;
    },
    onSuccess: () => { queryClient.invalidateQueries({ queryKey: ['all-access'] }); if (isAdmin) queryClient.invalidateQueries({ queryKey: ['me'] }); toast.success('Permissão concedida'); closeDialog(); },
  });

  const updateMutation = useMutation({
    mutationFn: async ({ id, data }) => {
      const result = await apiClient.entities.UserAccessLevel.update(id, data);
      if (isAdmin) await apiClient.functions.invoke('setUserAccess', { user_id: data.user_id, allowed_levels: data.access_levels });
      return result;
    },
    onSuccess: () => { queryClient.invalidateQueries({ queryKey: ['all-access'] }); queryClient.invalidateQueries({ queryKey: ['access'] }); if (isAdmin) queryClient.invalidateQueries({ queryKey: ['me'] }); toast.success('Permissão atualizada'); closeDialog(); },
  });

  const deleteMutation = useMutation({
    mutationFn: async (id) => {
      const record = accessRecords.find(r => r.id === id);
      const result = await apiClient.entities.UserAccessLevel.delete(id);
      if (record && isAdmin) await apiClient.functions.invoke('setUserAccess', { user_id: record.user_id, allowed_levels: ["público", "interno"] });
      return result;
    },
    onSuccess: () => { queryClient.invalidateQueries({ queryKey: ['all-access'] }); queryClient.invalidateQueries({ queryKey: ['access'] }); toast.success('Permissão removida'); },
  });

  const openCreate = () => {
    setEditing(null);
    setForm({ user_id: '', user_email: '', user_name: '', access_levels: ['público', 'interno'], notes: '' });
    setDialogOpen(true);
  };

  const openEdit = (record) => {
    setEditing(record);
    setForm({ user_id: record.user_id, user_email: record.user_email || '', user_name: record.user_name || '', access_levels: record.access_levels || [], notes: record.notes || '' });
    setDialogOpen(true);
  };

  const closeDialog = () => { setDialogOpen(false); setEditing(null); };

  const toggleLevel = (level) => {
    setForm(prev => ({
      ...prev,
      access_levels: prev.access_levels.includes(level)
        ? prev.access_levels.filter(l => l !== level)
        : [...prev.access_levels, level],
    }));
  };

  const handleUserSelect = (userId) => {
    const user = allUsers.find(u => u.id === userId);
    setForm(prev => ({
      ...prev,
      user_id: userId,
      user_email: user?.email || '',
      user_name: user?.full_name || '',
    }));
  };

  const handleSubmit = () => {
    if (!form.user_id) { toast.error('Selecione um usuário'); return; }
    if (form.access_levels.length === 0) { toast.error('Selecione ao menos um nível'); return; }
    const payload = { ...form, company_id: currentUser?.company_id || '' };
    if (editing) {
      updateMutation.mutate({ id: editing.id, data: payload });
    } else {
      createMutation.mutate(payload);
    }
  };

  if (loadingAccess) return null;
  if (!canManageProfessionalContent) return <Navigate to="/" replace />;

  const configuredUserIds = new Set(accessRecords.map(r => r.user_id));
  const nonAdminUsers = allUsers.filter(u => u.role !== 'admin');

  return (
    <div className="space-y-6 max-w-4xl">
      <BackHeader title="Controle de Acesso" backPath="/" />
      <div className="flex items-center justify-between">
        <div>
          <h1 className="font-heading text-2xl font-bold">Controle de Acesso</h1>
          <p className="text-sm text-muted-foreground mt-1">Gerencie os níveis de acesso dos usuários a documentos confidenciais</p>
        </div>
        {isAdmin && (
          <Button onClick={openCreate}>
            <UserPlus className="h-4 w-4 mr-2" /> Conceder Acesso
          </Button>
        )}
      </div>

      {/* Level Legend */}
      <div className="grid grid-cols-2 md:grid-cols-4 gap-3">
        {LEVELS.map(({ value, label, icon: Icon, desc, color }) => (
          <Card key={value} className="p-4">
            <div className="flex items-center gap-2 mb-1">
              <Icon className={`h-4 w-4 ${color}`} />
              <span className="font-medium text-sm">{label}</span>
            </div>
            <p className="text-xs text-muted-foreground">{desc}</p>
          </Card>
        ))}
      </div>

      {/* Admin note */}
      <div className="flex items-start gap-3 p-4 bg-primary/5 rounded-xl border border-primary/10">
        <ShieldAlert className="h-5 w-5 text-primary mt-0.5 flex-shrink-0" />
        <div className="text-sm">
          <p className="font-medium text-primary">Administradores têm acesso irrestrito</p>
          <p className="text-muted-foreground mt-0.5">Usuários com função <strong>admin</strong> visualizam todos os documentos automaticamente, independente do nível de confidencialidade.</p>
        </div>
      </div>

      {!isAdmin && (
        <div className="flex items-start gap-3 p-4 bg-primary/5 rounded-xl border border-primary/10">
          <ShieldAlert className="h-5 w-5 text-primary mt-0.5 flex-shrink-0" />
          <div className="text-sm">
            <p className="font-medium text-primary">Modo de edição</p>
            <p className="text-muted-foreground mt-0.5">Você pode ajustar os níveis de acesso dos usuários já cadastrados. A inclusão e remoção de usuários são restritas ao administrador da plataforma.</p>
          </div>
        </div>
      )}

      {/* Users with no access record */}
      {isAdmin && nonAdminUsers.filter(u => !configuredUserIds.has(u.id)).length > 0 && (
        <Card>
          <CardHeader className="pb-3">
            <CardTitle className="text-base flex items-center gap-2">
              <ShieldOff className="h-4 w-4 text-muted-foreground" />
              Usuários sem configuração de acesso
            </CardTitle>
          </CardHeader>
          <CardContent>
            <p className="text-sm text-muted-foreground mb-3">
              Estes usuários só visualizam documentos <strong>públicos</strong> e <strong>internos</strong> (padrão).
            </p>
            <div className="flex flex-wrap gap-2">
              {nonAdminUsers.filter(u => !configuredUserIds.has(u.id)).map(u => (
                <div key={u.id} className="flex items-center gap-2 px-3 py-1.5 bg-muted rounded-lg">
                  <div className="h-6 w-6 rounded-full bg-primary/10 flex items-center justify-center">
                    <span className="text-xs font-semibold text-primary">{(u.full_name || u.email)[0].toUpperCase()}</span>
                  </div>
                  <span className="text-sm">{u.full_name || u.email}</span>
                  <Button variant="ghost" size="sm" className="h-6 px-2 text-xs" onClick={() => { handleUserSelect(u.id); setDialogOpen(true); }}>
                    Configurar
                  </Button>
                </div>
              ))}
            </div>
          </CardContent>
        </Card>
      )}

      {/* Access Records */}
      <Card>
        <CardHeader className="pb-3">
          <CardTitle className="text-base flex items-center gap-2">
            <Users className="h-4 w-4" />
            Permissões configuradas ({accessRecords.length})
          </CardTitle>
        </CardHeader>
        <CardContent className="divide-y divide-border">
          {isLoading ? (
            <div className="py-8 flex justify-center"><Loader2 className="h-5 w-5 animate-spin text-muted-foreground" /></div>
          ) : accessRecords.length === 0 ? (
            <div className="py-10 text-center">
              <Lock className="h-10 w-10 text-muted-foreground/20 mx-auto mb-2" />
              <p className="text-sm text-muted-foreground">Nenhuma permissão personalizada configurada</p>
            </div>
          ) : (
            accessRecords.map(record => (
              <UserAccessRow
                key={record.id}
                record={record}
                onEdit={openEdit}
                onDelete={isAdmin ? (r) => { if (confirm(`Remover permissões de ${r.user_name || r.user_email}?`)) deleteMutation.mutate(r.id); } : null}
              />
            ))
          )}
        </CardContent>
      </Card>

      {/* Dialog */}
      <Dialog open={dialogOpen} onOpenChange={closeDialog}>
        <DialogContent className="max-w-md">
          <DialogHeader>
            <DialogTitle className="font-heading">{editing ? 'Editar Permissão' : 'Conceder Acesso'}</DialogTitle>
          </DialogHeader>
          <div className="space-y-5 py-2">
            {/* User selector */}
            <div className="space-y-2">
              <Label>Usuário *</Label>
              {editing ? (
                <div className="flex items-center gap-3 p-3 bg-muted rounded-lg">
                  <div className="h-8 w-8 rounded-full bg-primary/10 flex items-center justify-center">
                    <span className="text-sm font-semibold text-primary">{(form.user_name || form.user_email || '?')[0].toUpperCase()}</span>
                  </div>
                  <div>
                    <p className="text-sm font-medium">{form.user_name}</p>
                    <p className="text-xs text-muted-foreground">{form.user_email}</p>
                  </div>
                </div>
              ) : (
                <select
                  className="w-full h-10 rounded-md border border-input bg-background px-3 text-sm"
                  value={form.user_id}
                  onChange={e => handleUserSelect(e.target.value)}
                >
                  <option value="">Selecione um usuário...</option>
                  {nonAdminUsers.map(u => (
                    <option key={u.id} value={u.id}>{u.full_name || u.email} ({u.email})</option>
                  ))}
                </select>
              )}
            </div>

            <Separator />

            {/* Access levels */}
            <div className="space-y-3">
              <Label>Níveis de acesso *</Label>
              <div className="space-y-2.5">
                {LEVELS.map(({ value, label, icon: Icon, desc, color }) => (
                  <label key={value} className="flex items-start gap-3 p-3 rounded-lg border cursor-pointer hover:bg-muted/50 transition-colors">
                    <Checkbox
                      checked={form.access_levels.includes(value)}
                      onCheckedChange={() => toggleLevel(value)}
                      className="mt-0.5"
                    />
                    <div className="flex-1">
                      <div className="flex items-center gap-2">
                        <Icon className={`h-3.5 w-3.5 ${color}`} />
                        <span className="text-sm font-medium">{label}</span>
                      </div>
                      <p className="text-xs text-muted-foreground mt-0.5">{desc}</p>
                    </div>
                  </label>
                ))}
              </div>
            </div>

            <div className="space-y-2">
              <Label htmlFor="notes">Observações</Label>
              <Input id="notes" value={form.notes} onChange={e => setForm(p => ({ ...p, notes: e.target.value }))} placeholder="Ex: Acesso temporário até 31/12/2025" />
            </div>
          </div>
          <DialogFooter>
            <Button variant="outline" onClick={closeDialog}>Cancelar</Button>
            <Button onClick={handleSubmit} disabled={createMutation.isPending || updateMutation.isPending}>
              {(createMutation.isPending || updateMutation.isPending) && <Loader2 className="h-4 w-4 mr-2 animate-spin" />}
              {editing ? 'Salvar' : 'Conceder Acesso'}
            </Button>
          </DialogFooter>
        </DialogContent>
      </Dialog>
    </div>
  );
}
