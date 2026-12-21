import React, { useMemo } from 'react';
import { apiClient } from '@/api/entityClient';
import { useQuery } from '@tanstack/react-query';
import { Tabs, TabsContent, TabsList, TabsTrigger } from '@/components/ui/tabs';
import { Button } from '@/components/ui/button';
import { Skeleton } from '@/components/ui/skeleton';
import { Scale, FileText, CalendarClock, LogOut, ShieldCheck, ClipboardList } from 'lucide-react';
import { useAccessControl } from '@/hooks/useAccessControl';
import { useAuth } from '@/lib/AuthContext';
import PortalCaseCard from '@/components/portal/PortalCaseCard';
import PortalPendingRequests from '@/components/portal/PortalPendingRequests';
import PortalDocuments from '@/components/portal/PortalDocuments';
import PortalAppointments from '@/components/portal/PortalAppointments';

export default function ClientPortal() {
  const { currentUser, isLoading: loadingUser } = useAccessControl();
  const { logout } = useAuth();
  const clientId = currentUser?.linked_client_id;

  const { data: cases = [], isLoading: loadingCases } = useQuery({
    queryKey: ['portal-cases', clientId],
    queryFn: () => apiClient.entities.LegalCase.filter({ client_id: clientId, visible_to_client: true }, '-created_date', 50),
    enabled: !!clientId,
  });

  const { data: movements = [] } = useQuery({
    queryKey: ['portal-movements', clientId],
    queryFn: () => apiClient.entities.CaseMovement.filter({ client_id: clientId, visible_to_client: true }, '-movement_date', 200),
    enabled: !!clientId,
  });

  const { data: documents = [] } = useQuery({
    queryKey: ['portal-documents', clientId],
    queryFn: () => apiClient.entities.Document.filter({ client_id: clientId, visible_to_client: true }, '-created_date', 100),
    enabled: !!clientId,
  });

  const { data: deadlines = [] } = useQuery({
    queryKey: ['portal-deadlines', clientId],
    queryFn: () => apiClient.entities.LegalDeadline.filter({ client_id: clientId, visible_to_client: true }, 'fatal_due_date', 100),
    enabled: !!clientId,
  });

  const { data: requests = [], isLoading: loadingRequests } = useQuery({
    queryKey: ['portal-requests', clientId],
    queryFn: () => apiClient.entities.DocumentRequest.filter({ client_id: clientId }, '-created_date', 100),
    enabled: !!clientId,
  });

  const pendingCount = useMemo(
    () => requests.filter(item => ['pendente', 'recusado'].includes(item.status)).length,
    [requests],
  );

  const movementsByCase = useMemo(() => {
    const map = new Map();
    movements.forEach(movement => {
      const list = map.get(movement.case_id) || [];
      list.push(movement);
      map.set(movement.case_id, list);
    });
    return map;
  }, [movements]);

  const appointments = useMemo(
    () => deadlines.filter(item => ['audiencia', 'pericia', 'diligencia'].includes(item.deadline_type)),
    [deadlines],
  );

  const loading = loadingUser || loadingCases || loadingRequests;

  return (
    <div className="min-h-screen bg-background">
      <header className="border-b bg-card">
        <div className="max-w-4xl mx-auto px-4 py-4 flex items-center justify-between gap-3">
          <div className="flex items-center gap-3 min-w-0">
            <div className="h-10 w-10 rounded-lg bg-primary flex items-center justify-center flex-shrink-0">
              <Scale className="h-5 w-5 text-primary-foreground" />
            </div>
            <div className="min-w-0">
              <p className="text-[10px] uppercase tracking-[0.2em] text-muted-foreground">Portal do Cliente</p>
              <h1 className="font-heading text-lg font-semibold truncate">
                {currentUser?.linked_client_name || currentUser?.full_name || 'Meu portal'}
              </h1>
            </div>
          </div>
          <Button variant="ghost" size="sm" onClick={() => logout()}>
            <LogOut className="h-4 w-4 mr-1.5" /> Sair
          </Button>
        </div>
      </header>

      <main className="max-w-4xl mx-auto px-4 py-6 pb-16">
        {!clientId ? (
          <div className="rounded-xl border bg-card p-8 text-center space-y-2">
            <ShieldCheck className="h-10 w-10 text-muted-foreground/30 mx-auto" />
            <p className="font-heading font-semibold">Acesso ainda não vinculado</p>
            <p className="text-sm text-muted-foreground max-w-md mx-auto">
              Seu login existe, mas ainda não está ligado a um cadastro de cliente.
              Fale com o escritório para liberar seu acesso ao portal.
            </p>
          </div>
        ) : loading ? (
          <div className="space-y-4">
            <Skeleton className="h-10 w-64" />
            <Skeleton className="h-40 rounded-xl" />
            <Skeleton className="h-40 rounded-xl" />
          </div>
        ) : (
          <Tabs defaultValue="processos" className="space-y-4">
            <TabsList className="w-full justify-start overflow-x-auto">
              <TabsTrigger value="processos">
                <Scale className="h-3.5 w-3.5 mr-1.5" /> Meus Processos
              </TabsTrigger>
              <TabsTrigger value="documentos">
                <ClipboardList className="h-3.5 w-3.5 mr-1.5" /> Documentos e Pendências
                {pendingCount > 0 && (
                  <span className="ml-1.5 rounded-full bg-primary text-primary-foreground text-[10px] px-1.5">
                    {pendingCount}
                  </span>
                )}
              </TabsTrigger>
              <TabsTrigger value="compromissos">
                <CalendarClock className="h-3.5 w-3.5 mr-1.5" /> Próximos Compromissos
              </TabsTrigger>
            </TabsList>

            <TabsContent value="processos" className="space-y-4 mt-4">
              {cases.length === 0 ? (
                <div className="py-16 text-center rounded-xl border bg-muted/20">
                  <Scale className="h-10 w-10 text-muted-foreground/25 mx-auto mb-2" />
                  <p className="text-sm text-muted-foreground">Nenhum processo liberado para acompanhamento</p>
                </div>
              ) : (
                cases.map(item => (
                  <PortalCaseCard
                    key={item.id}
                    legalCase={item}
                    movements={movementsByCase.get(item.id) || []}
                  />
                ))
              )}
            </TabsContent>

            <TabsContent value="documentos" className="space-y-6 mt-4">
              <section className="space-y-3">
                <div>
                  <h2 className="font-heading text-base font-semibold">Pendências documentais</h2>
                  <p className="text-xs text-muted-foreground">Envie os arquivos solicitados pelo escritório.</p>
                </div>
                <PortalPendingRequests requests={requests} currentUser={currentUser} />
              </section>

              <section className="space-y-3">
                <div>
                  <h2 className="font-heading text-base font-semibold flex items-center gap-1.5">
                    <FileText className="h-4 w-4 text-primary/60" /> Documentos disponíveis
                  </h2>
                  <p className="text-xs text-muted-foreground">Arquivos liberados pelo escritório para você.</p>
                </div>
                <PortalDocuments documents={documents} currentUser={currentUser} />
              </section>
            </TabsContent>

            <TabsContent value="compromissos" className="space-y-3 mt-4">
              <div>
                <h2 className="font-heading text-base font-semibold">Audiências e perícias</h2>
                <p className="text-xs text-muted-foreground">Compromissos compartilhados pela equipe.</p>
              </div>
              <PortalAppointments deadlines={appointments} />
            </TabsContent>
          </Tabs>
        )}
      </main>
    </div>
  );
}
