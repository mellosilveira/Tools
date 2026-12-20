import React, { useState } from 'react';
import { apiClient } from '@/api/entityClient';
import { useQuery, useMutation, useQueryClient } from '@tanstack/react-query';
import { useAccessControl } from '@/hooks/useAccessControl';
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { Label } from '@/components/ui/label';
import { Badge } from '@/components/ui/badge';
import { Tabs, TabsContent, TabsList, TabsTrigger } from '@/components/ui/tabs';
import { Switch } from '@/components/ui/switch';
import { Dialog, DialogContent, DialogHeader, DialogTitle, DialogFooter } from '@/components/ui/dialog';
import { Building2, Users as UsersIcon, Plus, Loader2, Shield, Pencil, Database } from 'lucide-react';
import { toast } from 'sonner';
import BackHeader from '@/components/layout/BackHeader';
import { Navigate } from 'react-router-dom';
import DataMigration from '@/components/admin/DataMigration';

const ROLE_DEFINITIONS = [
  { value: 'admin', label: 'Sócio Administrador', desc: 'Acesso total à plataforma (todas as empresas)', color: 'bg-red-100 text-red-700 border-red-200' },
  { value: 'admin_profissional', label: 'Controladoria Jurídica', desc: 'Gestão total do escritório, do cofre e dos níveis de acesso', color: 'bg-blue-100 text-blue-700 border-blue-200' },
  { value: 'gerente', label: 'Coordenador / Gestor', desc: 'Coordena processos, clientes e permissões da equipe', color: 'bg-purple-100 text-purple-700 border-purple-200' },
  { value: 'profissional', label: 'Advogado', desc: 'Atua nos próprios processos e documentos', color: 'bg-emerald-100 text-emerald-700 border-emerald-200' },
  { value: 'leitura_profissional', label: 'Paralegal / Estagiário (Leitura)', desc: 'Consulta processos e documentos sem editar', color: 'bg-sky-100 text-sky-700 border-sky-200' },
  { value: 'admin_estudos', label: 'Administrador de Estudos', desc: 'Gestão do ambiente Estudos & Jogos: provas, questões e trilhas', color: 'bg-indigo-100 text-indigo-700 border-indigo-200' },
  { value: 'estudante', label: 'Estudante', desc: 'Acesso completo ao ambiente Estudos & Jogos', color: 'bg-orange-100 text-orange-700 border-orange-200' },
  { value: 'convidado', label: 'Cliente / Externo', desc: 'Acesso externo de leitura a documentos compartilhados', color: 'bg-gray-100 text-gray-700 border-gray-200' },
];

const STUDY_ROLES = ['admin_estudos', 'estudante'];

const INACTIVE_ROLE = { label: 'Sem perfil ativo', desc: 'Perfil legado sem acesso ao sistema atual', color: 'bg-muted text-muted-foreground border-border' };

const COMPANY_TYPES = {
  escritorio_advocacia: 'Escritório de Advocacia',
  setor_juridico: 'Setor Jurídico',
  consultoria_juridica: 'Consultoria Jurídica',
  outro: 'Outro',
};

export default function RoleManagement() {
  const queryClient = useQueryClient();
  const { canManageUsers, isLoading: loadingAccess } = useAccessControl();
  const [companyDialog, setCompanyDialog] = useState(false);
  const [editingUser, setEditingUser] = useState(null);
  const [companyForm, setCompanyForm] = useState({ name: '', type: 'escritorio_advocacia', industry: '', description: '' });
  const [userForm, setUserForm] = useState({ role: 'profissional', company_id: '', can_access_study: false });

  const { data: companies = [], isLoading: loadingCompanies } = useQuery({
    queryKey: ['companies'],
    queryFn: () => apiClient.entities.Company.list('-created_date', 100),
  });

  const { data: users = [], isLoading: loadingUsers } = useQuery({
    queryKey: ['users'],
    queryFn: () => apiClient.entities.User.list(),
  });

  const createCompanyMutation = useMutation({
    mutationFn: (data) => apiClient.entities.Company.create(data),
    onSuccess: () => { queryClient.invalidateQueries({ queryKey: ['companies'] }); toast.success('Empresa criada'); setCompanyDialog(false); setCompanyForm({ name: '', type: 'escritorio_advocacia', industry: '', description: '' }); },
  });

  const updateUserMutation = useMutation({
    mutationFn: async ({ id, data }) => {
      const response = await apiClient.functions.invoke('setUserAccess', { user_id: id, ...data });
      return response.data;
    },
    onSuccess: () => { queryClient.invalidateQueries({ queryKey: ['users'] }); queryClient.invalidateQueries({ queryKey: ['me'] }); toast.success('Permissão atualizada'); setEditingUser(null); },
    onError: (error) => toast.error(error?.response?.data?.error || 'Não foi possível atualizar a permissão'),
  });

  if (loadingAccess) return null;
  if (!canManageUsers) return <Navigate to="/" replace />;

  const getRoleDef = (r) => ROLE_DEFINITIONS.find(d => d.value === r) || INACTIVE_ROLE;
  const usersByCompany = (cid) => users.filter(u => u.company_id === cid);
  const unassignedUsers = users.filter(u => !u.company_id);

  const openEditUser = (user) => {
    setEditingUser(user);
    setUserForm({
      role: user.role || 'profissional',
      company_id: user.company_id || '',
      can_access_study: !!user.can_access_study,
    });
  };

  const handleUserSubmit = () => {
    // Prevent removing admin role from the last admin
    if (editingUser.role === 'admin' && userForm.role !== 'admin') {
      const adminCount = users.filter(u => u.role === 'admin').length;
      if (adminCount <= 1) {
        toast.error('Não é possível remover o último administrador do sistema');
        return;
      }
    }
    const managementRoles = ['admin', 'admin_profissional', 'gerente'];
    const allowed_levels = managementRoles.includes(userForm.role)
      ? ['público', 'interno', 'confidencial', 'restrito']
      : ['público', 'interno'];
    updateUserMutation.mutate({
      id: editingUser.id,
      data: {
        role: userForm.role,
        company_id: userForm.company_id,
        allowed_levels,
        can_access_study: STUDY_ROLES.includes(userForm.role) ? true : !!userForm.can_access_study,
      },
    });
  };

  const handleCompanySubmit = () => {
    if (!companyForm.name) { toast.error('Informe o nome da empresa'); return; }
    createCompanyMutation.mutate(companyForm);
  };

  return (
    <div className="space-y-6 max-w-5xl">
      <BackHeader title="Permissões e Empresas" backPath="/" />
      <div>
        <h1 className="font-heading text-2xl font-bold flex items-center gap-2">
          <Shield className="h-6 w-6 text-primary" /> Permissões e Empresas
        </h1>
        <p className="text-sm text-muted-foreground mt-1">Gerencie escritórios, usuários e os perfis jurídicos de acesso (RBAC)</p>
      </div>

      <Tabs defaultValue="companies">
        <TabsList>
          <TabsTrigger value="companies" className="gap-2"><Building2 className="h-4 w-4" /> Empresas</TabsTrigger>
          <TabsTrigger value="users" className="gap-2"><UsersIcon className="h-4 w-4" /> Usuários</TabsTrigger>
          <TabsTrigger value="roles" className="gap-2"><Shield className="h-4 w-4" /> Grupos</TabsTrigger>
          <TabsTrigger value="migration" className="gap-2"><Database className="h-4 w-4" /> Migração</TabsTrigger>
        </TabsList>

        <TabsContent value="companies" className="space-y-4">
          <div className="flex justify-end">
            <Button onClick={() => setCompanyDialog(true)}><Plus className="h-4 w-4 mr-2" /> Nova Empresa</Button>
          </div>
          {loadingCompanies ? (
            <div className="py-8 flex justify-center"><Loader2 className="h-5 w-5 animate-spin text-muted-foreground" /></div>
          ) : companies.length === 0 ? (
            <Card><CardContent className="py-10 text-center"><Building2 className="h-10 w-10 text-muted-foreground/20 mx-auto mb-2" /><p className="text-sm text-muted-foreground">Nenhuma empresa cadastrada</p></CardContent></Card>
          ) : (
            <div className="grid grid-cols-1 md:grid-cols-2 gap-4">
              {companies.map(company => (
                <Card key={company.id}>
                  <CardContent className="p-5">
                    <div className="flex items-start justify-between mb-2">
                      <div>
                        <h3 className="font-heading font-semibold">{company.name}</h3>
                        <Badge variant="outline" className="mt-1 text-xs">{COMPANY_TYPES[company.type] || company.type}</Badge>
                      </div>
                      <Badge variant="secondary" className="text-xs">{usersByCompany(company.id).length} usuários</Badge>
                    </div>
                    {company.industry && <p className="text-xs text-muted-foreground mt-1">{company.industry}</p>}
                    {company.description && <p className="text-xs text-muted-foreground mt-1 line-clamp-2">{company.description}</p>}
                  </CardContent>
                </Card>
              ))}
            </div>
          )}
        </TabsContent>

        <TabsContent value="users" className="space-y-4">
          {loadingUsers ? (
            <div className="py-8 flex justify-center"><Loader2 className="h-5 w-5 animate-spin text-muted-foreground" /></div>
          ) : (
            <>
              {unassignedUsers.length > 0 && (
                <Card className="border-amber-200">
                  <CardHeader className="pb-3"><CardTitle className="text-sm flex items-center gap-2 text-amber-700"><UsersIcon className="h-4 w-4" /> Sem empresa ({unassignedUsers.length})</CardTitle></CardHeader>
                  <CardContent className="divide-y">
                    {unassignedUsers.map(u => (
                      <div key={u.id} className="flex items-center gap-3 py-3">
                        <div className="h-8 w-8 rounded-full bg-primary/10 flex items-center justify-center text-xs font-semibold text-primary">{(u.full_name || u.email)[0].toUpperCase()}</div>
                        <div className="flex-1 min-w-0"><p className="text-sm font-medium">{u.full_name || '—'}</p><p className="text-xs text-muted-foreground truncate">{u.email}</p></div>
                        <Badge variant="outline" className="text-xs">{getRoleDef(u.role).label}</Badge>
                        <Button variant="ghost" size="sm" onClick={() => openEditUser(u)}><Pencil className="h-3.5 w-3.5" /></Button>
                      </div>
                    ))}
                  </CardContent>
                </Card>
              )}
              {companies.map(company => {
                const cu = usersByCompany(company.id);
                if (cu.length === 0) return null;
                return (
                  <Card key={company.id}>
                    <CardHeader className="pb-3"><CardTitle className="text-base flex items-center gap-2"><Building2 className="h-4 w-4 text-muted-foreground" /> {company.name} <Badge variant="secondary" className="text-xs ml-auto">{cu.length}</Badge></CardTitle></CardHeader>
                    <CardContent className="divide-y">
                      {cu.map(u => {
                        const rd = getRoleDef(u.role);
                        return (
                          <div key={u.id} className="flex items-center gap-3 py-3">
                            <div className="h-8 w-8 rounded-full bg-primary/10 flex items-center justify-center text-xs font-semibold text-primary">{(u.full_name || u.email)[0].toUpperCase()}</div>
                            <div className="flex-1 min-w-0"><p className="text-sm font-medium">{u.full_name || '—'}</p><p className="text-xs text-muted-foreground truncate">{u.email}</p></div>
                            <Badge className={`text-xs border ${rd.color}`}>{rd.label}</Badge>
                            <Button variant="ghost" size="sm" onClick={() => openEditUser(u)}><Pencil className="h-3.5 w-3.5" /></Button>
                          </div>
                        );
                      })}
                    </CardContent>
                  </Card>
                );
              })}
            </>
          )}
        </TabsContent>

        <TabsContent value="roles" className="space-y-4">
          <div className="grid grid-cols-1 md:grid-cols-2 gap-3">
            {ROLE_DEFINITIONS.map(({ value, label, desc, color }) => (
              <Card key={value}>
                <CardContent className="p-4">
                  <Badge className={`text-xs border ${color}`}>{label}</Badge>
                  <p className="text-xs text-muted-foreground mt-2">{desc}</p>
                </CardContent>
              </Card>
            ))}
          </div>
        </TabsContent>

        <TabsContent value="migration" className="space-y-4">
          <DataMigration />
        </TabsContent>
      </Tabs>

      <Dialog open={companyDialog} onOpenChange={setCompanyDialog}>
        <DialogContent className="max-w-md">
          <DialogHeader><DialogTitle className="font-heading">Nova Empresa</DialogTitle></DialogHeader>
          <div className="space-y-4 py-2">
            <div className="space-y-2"><Label>Nome *</Label><Input value={companyForm.name} onChange={e => setCompanyForm(p => ({ ...p, name: e.target.value }))} placeholder="Ex: Silva & Associados" /></div>
            <div className="space-y-2"><Label>Tipo</Label>
              <select className="w-full h-10 rounded-md border border-input bg-background px-3 text-sm" value={companyForm.type} onChange={e => setCompanyForm(p => ({ ...p, type: e.target.value }))}>
                {Object.entries(COMPANY_TYPES).map(([v, l]) => <option key={v} value={v}>{l}</option>)}
              </select>
            </div>
            <div className="space-y-2"><Label>Setor/Área</Label><Input value={companyForm.industry} onChange={e => setCompanyForm(p => ({ ...p, industry: e.target.value }))} placeholder="Ex: Direito Tributário" /></div>
            <div className="space-y-2"><Label>Descrição</Label><Input value={companyForm.description} onChange={e => setCompanyForm(p => ({ ...p, description: e.target.value }))} /></div>
          </div>
          <DialogFooter>
            <Button variant="outline" onClick={() => setCompanyDialog(false)}>Cancelar</Button>
            <Button onClick={handleCompanySubmit} disabled={createCompanyMutation.isPending}>{createCompanyMutation.isPending && <Loader2 className="h-4 w-4 mr-2 animate-spin" />} Criar</Button>
          </DialogFooter>
        </DialogContent>
      </Dialog>

      <Dialog open={!!editingUser} onOpenChange={(open) => { if (!open) setEditingUser(null); }}>
        <DialogContent className="max-w-md">
          <DialogHeader><DialogTitle className="font-heading">Editar Permissão</DialogTitle></DialogHeader>
          {editingUser && (
            <div className="space-y-4 py-2">
              <div className="flex items-center gap-3 p-3 bg-muted rounded-lg">
                <div className="h-9 w-9 rounded-full bg-primary/10 flex items-center justify-center text-sm font-semibold text-primary">{(editingUser.full_name || editingUser.email)[0].toUpperCase()}</div>
                <div><p className="text-sm font-medium">{editingUser.full_name}</p><p className="text-xs text-muted-foreground">{editingUser.email}</p></div>
              </div>
              <div className="space-y-2"><Label>Empresa</Label>
                <select className="w-full h-10 rounded-md border border-input bg-background px-3 text-sm" value={userForm.company_id} onChange={e => setUserForm(p => ({ ...p, company_id: e.target.value }))}>
                  <option value="">Sem empresa</option>
                  {companies.map(c => <option key={c.id} value={c.id}>{c.name}</option>)}
                </select>
              </div>
              <div className="space-y-2"><Label>Grupo de Permissão</Label>
                <select className="w-full h-10 rounded-md border border-input bg-background px-3 text-sm" value={userForm.role} onChange={e => setUserForm(p => ({ ...p, role: e.target.value }))}>
                  {ROLE_DEFINITIONS.map(r => <option key={r.value} value={r.value}>{r.label} — {r.desc}</option>)}
                </select>
              </div>
              {!STUDY_ROLES.includes(userForm.role) && (
                <div className="flex items-start justify-between gap-3 rounded-lg border p-3">
                  <div>
                    <p className="text-sm font-medium">Ambiente Estudos &amp; Jogos</p>
                    <p className="text-xs text-muted-foreground mt-0.5">
                      Habilita a academia (treino, Show do Milhão e trilhas) para este perfil jurídico pelo seletor de ambiente.
                    </p>
                  </div>
                  <Switch
                    checked={!!userForm.can_access_study}
                    onCheckedChange={(value) => setUserForm(p => ({ ...p, can_access_study: value }))}
                  />
                </div>
              )}
            </div>
          )}
          <DialogFooter>
            <Button variant="outline" onClick={() => setEditingUser(null)}>Cancelar</Button>
            <Button onClick={handleUserSubmit} disabled={updateUserMutation.isPending}>{updateUserMutation.isPending && <Loader2 className="h-4 w-4 mr-2 animate-spin" />} Salvar</Button>
          </DialogFooter>
        </DialogContent>
      </Dialog>
    </div>
  );
}
