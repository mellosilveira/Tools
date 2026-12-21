import React, { useState } from 'react';
import { apiClient } from '@/api/entityClient';
import { useQuery } from '@tanstack/react-query';
import { Card, CardContent } from '@/components/ui/card';
import { Button } from '@/components/ui/button';
import { Loader2, Database, AlertTriangle, CheckCircle } from 'lucide-react';
import { toast } from 'sonner';

const ENTITIES = [
  { key: 'Document', label: 'Documentos', entity: apiClient.entities.Document },
  { key: 'AuditLog', label: 'Logs de Auditoria', entity: apiClient.entities.AuditLog },
  { key: 'UserAccessLevel', label: 'Níveis de Acesso', entity: apiClient.entities.UserAccessLevel },
  { key: 'UserProgress', label: 'Progresso de Estudo', entity: apiClient.entities.UserProgress },
];

export default function DataMigration() {
  const [migrating, setMigrating] = useState(false);
  const [results, setResults] = useState(null);

  const { data: users = [] } = useQuery({
    queryKey: ['users'],
    queryFn: () => apiClient.entities.User.list(),
  });

  const handleMigrate = async () => {
    setMigrating(true);
    setResults(null);
    const userCompanyMap = new Map(users.map(u => [u.id, u.company_id || '']));
    const res = {};

    for (const { key, label, entity } of ENTITIES) {
      try {
        const records = await entity.list('-created_date', 500);
        const withoutCo = records.filter(r => !r.company_id);
        const toUpdate = withoutCo
          .map(r => ({
            id: r.id,
            company_id: userCompanyMap.get(r.created_by_id) || userCompanyMap.get(r.user_id) || '',
          }))
          .filter(r => r.company_id);

        if (toUpdate.length > 0) {
          await entity.bulkUpdate(toUpdate);
        }

        res[key] = { label, orphaned: withoutCo.length, migrated: toUpdate.length, skipped: withoutCo.length - toUpdate.length };
      } catch (e) {
        res[key] = { label, error: e.message };
      }
    }

    setResults(res);
    setMigrating(false);
    toast.success('Migração concluída');
  };

  return (
    <div className="space-y-4">
      <Card className="border-amber-200">
        <CardContent className="p-5">
          <div className="flex items-start gap-3">
            <AlertTriangle className="h-5 w-5 text-amber-600 mt-0.5 flex-shrink-0" />
            <div>
              <p className="font-medium text-sm">Migração de Dados Multi-tenant</p>
              <p className="text-xs text-muted-foreground mt-1">
                Registros criados antes do RBAC não possuem <code className="text-foreground">company_id</code>, ficando invisíveis para administradores de empresa.
                Esta ferramenta atribui o <code className="text-foreground">company_id</code> do criador a cada registro órfão.
                Registros cujo criador não tem empresa atribuída serão pulados (atribua uma empresa ao criador primeiro).
              </p>
            </div>
          </div>
        </CardContent>
      </Card>

      <Button onClick={handleMigrate} disabled={migrating || users.length === 0}>
        {migrating ? <Loader2 className="h-4 w-4 mr-2 animate-spin" /> : <Database className="h-4 w-4 mr-2" />}
        {migrating ? 'Migrando...' : 'Executar Migração'}
      </Button>

      {results && (
        <div className="space-y-2">
          {Object.entries(results).map(([key, r]) => (
            <Card key={key}>
              <CardContent className="p-4 flex items-center justify-between">
                <div>
                  <p className="text-sm font-medium">{r.label}</p>
                  {r.error ? (
                    <p className="text-xs text-destructive">Erro: {r.error}</p>
                  ) : (
                    <p className="text-xs text-muted-foreground">
                      {r.orphaned} órfão{r.orphaned !== 1 ? 's' : ''} → {r.migrated} migrado{r.migrated !== 1 ? 's' : ''}{r.skipped > 0 ? `, ${r.skipped} pulado${r.skipped !== 1 ? 's' : ''}` : ''}
                    </p>
                  )}
                </div>
                {r.migrated > 0 && <CheckCircle className="h-4 w-4 text-green-600 flex-shrink-0" />}
              </CardContent>
            </Card>
          ))}
        </div>
      )}
    </div>
  );
}
