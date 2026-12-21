import React, { useState } from 'react';
import { apiClient } from '@/api/entityClient';
import { useQuery } from '@tanstack/react-query';
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import {
    Dialog, DialogContent, DialogHeader, DialogTitle, DialogFooter, DialogDescription
} from '@/components/ui/dialog';
import { User, LogOut, Trash2, Shield, Mail, Palette, Info, ChevronRight, Cpu } from 'lucide-react';
import { Link } from 'react-router-dom';
import { toast } from 'sonner';
import ThemeToggle from '@/components/ThemeToggle';
import DatajudKeyCard from '@/components/settings/DatajudKeyCard';
import DataExportCard from '@/components/settings/DataExportCard';
import { Tabs, TabsContent, TabsList, TabsTrigger } from '@/components/ui/tabs';
import { useAuth } from '@/lib/AuthContext';

export default function Settings() {
    const { logout } = useAuth();
    const [deleteOpen, setDeleteOpen] = useState(false);
    const [confirmText, setConfirmText] = useState('');
    const [deleting, setDeleting] = useState(false);

    const { data: user } = useQuery({ queryKey: ['me'], queryFn: () => apiClient.auth.me() });
    const isAdmin = user?.role === 'admin';
    const { data: users = [] } = useQuery({
        queryKey: ['users'],
        queryFn: () => apiClient.entities.User.list(),
        enabled: isAdmin,
    });

    const handleDelete = async () => {
        if (confirmText !== 'EXCLUIR') return;
        if (isAdmin && users.filter(u => u.role === 'admin').length <= 1) {
            toast.error('Não é possível excluir o último administrador do sistema');
            return;
        }
        setDeleting(true);
        try {
            await apiClient.entities.User.delete(user.id);
            toast.success('Conta excluída com sucesso');
            await logout();
        } catch (err) {
            toast.error('Não foi possível excluir a conta. Entre em contato com o suporte.');
            setDeleting(false);
        }
    };

    return (
        <div className="max-w-2xl mx-auto space-y-6">
            <div>
                <h1 className="font-heading text-2xl font-bold">Ajustes</h1>
                <p className="text-sm text-muted-foreground mt-1">Gerencie sua conta e preferências</p>
            </div>

            <Tabs defaultValue="conta" className="space-y-6">
                <TabsList className={isAdmin ? 'grid w-full grid-cols-2' : 'hidden'}>
                    <TabsTrigger value="conta">Conta</TabsTrigger>
                    <TabsTrigger value="exportar">Exportar Dados / Backup</TabsTrigger>
                </TabsList>

                <TabsContent value="conta" className="space-y-6">

                    {/* Profile */}
                    <Card>
                        <CardHeader>
                            <CardTitle className="text-base flex items-center gap-2">
                                <User className="h-4 w-4" /> Perfil
                            </CardTitle>
                        </CardHeader>
                        <CardContent>
                            <div className="flex items-center gap-3">
                                <div className="h-12 w-12 rounded-full bg-primary/10 flex items-center justify-center">
                                    <span className="text-lg font-semibold text-primary">
                                        {(user?.full_name || user?.email || '?')[0]?.toUpperCase()}
                                    </span>
                                </div>
                                <div>
                                    <p className="font-medium">{user?.full_name || 'Usuário'}</p>
                                    <p className="text-sm text-muted-foreground flex items-center gap-1">
                                        <Mail className="h-3 w-3" /> {user?.email}
                                    </p>
                                </div>
                            </div>
                        </CardContent>
                    </Card>

                    {/* Appearance */}
                    <Card>
                        <CardHeader>
                            <CardTitle className="text-base flex items-center gap-2">
                                <Palette className="h-4 w-4" /> Aparência
                            </CardTitle>
                        </CardHeader>
                        <CardContent className="space-y-2">
                            <p className="text-sm text-muted-foreground">
                                Escolha o tema da aplicação. O modo escuro deixa a leitura de documentos mais confortável em ambientes com pouca luz.
                            </p>
                            <ThemeToggle />
                        </CardContent>
                    </Card>

                    {isAdmin && <DatajudKeyCard user={user} />}

                    {/* AI */}
                    {['admin', 'admin_profissional'].includes(user?.role) && (
                        <Card>
                            <CardContent className="p-4">
                                <Link to="/ai-settings" className="flex items-center justify-between gap-3 group">
                                    <div className="flex items-center gap-3">
                                        <div className="h-9 w-9 rounded-lg bg-primary/5 flex items-center justify-center">
                                            <Cpu className="h-4 w-4 text-primary/70" />
                                        </div>
                                        <div>
                                            <p className="text-sm font-medium">Inteligência Artificial</p>
                                            <p className="text-xs text-muted-foreground">Provedor, chave própria (BYOK) e política de sigilo</p>
                                        </div>
                                    </div>
                                    <ChevronRight className="h-4 w-4 text-muted-foreground/40 group-hover:text-primary transition-colors" />
                                </Link>
                            </CardContent>
                        </Card>
                    )}

                    {/* About */}
                    <Card>
                        <CardContent className="p-4">
                            <Link to="/sobre" className="flex items-center justify-between gap-3 group">
                                <div className="flex items-center gap-3">
                                    <div className="h-9 w-9 rounded-lg bg-primary/5 flex items-center justify-center">
                                        <Info className="h-4 w-4 text-primary/70" />
                                    </div>
                                    <div>
                                        <p className="text-sm font-medium">Sobre a plataforma</p>
                                        <p className="text-xs text-muted-foreground">Visão geral de cada funcionalidade</p>
                                    </div>
                                </div>
                                <ChevronRight className="h-4 w-4 text-muted-foreground/40 group-hover:text-primary transition-colors" />
                            </Link>
                        </CardContent>
                    </Card>

                    {/* Session */}
                    <Card>
                        <CardContent className="p-4">
                            <Button
                                variant="outline"
                                className="w-full"
                                onClick={() => logout()}
                            >
                                <LogOut className="h-4 w-4 mr-2" /> Sair da conta
                            </Button>
                        </CardContent>
                    </Card>

                    {/* Danger zone */}
                    <Card className="border-destructive/30">
                        <CardHeader>
                            <CardTitle className="text-base flex items-center gap-2 text-destructive">
                                <Shield className="h-4 w-4" /> Zona de Risco
                            </CardTitle>
                        </CardHeader>
                        <CardContent className="space-y-3">
                            <p className="text-sm text-muted-foreground">
                                A exclusão da conta é permanente e remove todos os seus dados. Esta ação não pode ser desfeita.
                            </p>
                            <Button
                                variant="destructive"
                                onClick={() => setDeleteOpen(true)}
                            >
                                <Trash2 className="h-4 w-4 mr-2" /> Excluir conta
                            </Button>
                        </CardContent>
                    </Card>

                </TabsContent>

                {isAdmin && (
                    <TabsContent value="exportar" className="space-y-6">
                        <DataExportCard user={user} />
                    </TabsContent>
                )}
            </Tabs>

            {/* Delete confirmation dialog */}
            <Dialog open={deleteOpen} onOpenChange={setDeleteOpen}>
                <DialogContent className="max-w-md">
                    <DialogHeader>
                        <DialogTitle className="text-destructive">Excluir conta</DialogTitle>
                        <DialogDescription>
                            Esta ação é permanente e não pode ser desfeita. Todos os seus dados serão removidos.
                            Digite <strong>EXCLUIR</strong> para confirmar.
                        </DialogDescription>
                    </DialogHeader>
                    <Input
                        value={confirmText}
                        onChange={e => setConfirmText(e.target.value)}
                        placeholder="Digite EXCLUIR"
                        className="mt-2"
                    />
                    <DialogFooter>
                        <Button variant="outline" onClick={() => setDeleteOpen(false)} disabled={deleting}>
                            Cancelar
                        </Button>
                        <Button
                            variant="destructive"
                            onClick={handleDelete}
                            disabled={confirmText !== 'EXCLUIR' || deleting}
                        >
                            {deleting ? 'Excluindo...' : 'Excluir conta'}
                        </Button>
                    </DialogFooter>
                </DialogContent>
            </Dialog>
        </div>
    );
}