import React from 'react';
import { Navigate, useSearchParams } from 'react-router-dom';
import { Tabs, TabsContent, TabsList, TabsTrigger } from '@/components/ui/tabs';
import { Calculator, Link2 } from 'lucide-react';
import MonetaryCalculator from '@/components/tools/MonetaryCalculator';
import LegalShortcuts from '@/components/tools/LegalShortcuts';
import { useAccessControl } from '@/hooks/useAccessControl';

export default function Ferramentas() {
  const { canAccessProfessional, isLoading } = useAccessControl();
  const [params] = useSearchParams();
  const caseId = params.get('case') || '';

  if (isLoading) return null;
  if (!canAccessProfessional) return <Navigate to="/training" replace />;

  return (
    <div className="space-y-6">
      <div>
        <h1 className="font-heading text-2xl md:text-3xl font-bold flex items-center gap-2">
          <Calculator className="h-6 w-6 text-primary" /> Ferramentas &amp; Cálculos
        </h1>
        <p className="text-sm text-muted-foreground mt-1">
          Atualização monetária com índices oficiais do Banco Central e acesso direto aos portais jurídicos.
        </p>
      </div>

      <Tabs defaultValue="calculadora">
        <TabsList className="w-full justify-start overflow-x-auto">
          <TabsTrigger value="calculadora">
            <Calculator className="h-3.5 w-3.5 mr-1.5" /> Atualização Monetária
          </TabsTrigger>
          <TabsTrigger value="atalhos">
            <Link2 className="h-3.5 w-3.5 mr-1.5" /> Atalhos Oficiais
          </TabsTrigger>
        </TabsList>

        <TabsContent value="calculadora" className="mt-4">
          <MonetaryCalculator initialCaseId={caseId} />
        </TabsContent>

        <TabsContent value="atalhos" className="mt-4">
          <LegalShortcuts initialCaseId={caseId} />
        </TabsContent>
      </Tabs>
    </div>
  );
}
