import React from 'react';
import { Card, CardContent } from '@/components/ui/card';
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from '@/components/ui/select';
import { Filter } from 'lucide-react';
import { PERIOD_OPTIONS } from '@/lib/reports';
import { PRACTICE_AREAS } from '@/lib/legalLabels';

export default function ReportFilters({ filters, onChange, clients, lawyers }) {
  const set = (field, value) => onChange({ ...filters, [field]: value });

  return (
    <Card>
      <CardContent className="p-3">
        <div className="flex flex-wrap items-center gap-2">
          <span className="text-xs text-muted-foreground flex items-center gap-1.5 mr-1">
            <Filter className="h-3.5 w-3.5" /> Filtros
          </span>

          <Select value={filters.period} onValueChange={value => set('period', value)}>
            <SelectTrigger className="h-8 w-[170px] text-sm"><SelectValue /></SelectTrigger>
            <SelectContent>
              {PERIOD_OPTIONS.map(option => <SelectItem key={option.value} value={option.value}>{option.label}</SelectItem>)}
            </SelectContent>
          </Select>

          <Select value={filters.area} onValueChange={value => set('area', value)}>
            <SelectTrigger className="h-8 w-[170px] text-sm"><SelectValue placeholder="Área" /></SelectTrigger>
            <SelectContent>
              <SelectItem value="all">Todas as áreas</SelectItem>
              {PRACTICE_AREAS.map(area => <SelectItem key={area} value={area}>{area}</SelectItem>)}
            </SelectContent>
          </Select>

          <Select value={filters.clientId} onValueChange={value => set('clientId', value)}>
            <SelectTrigger className="h-8 w-[220px] text-sm"><SelectValue placeholder="Cliente" /></SelectTrigger>
            <SelectContent>
              <SelectItem value="all">Todos os clientes</SelectItem>
              {clients.map(client => <SelectItem key={client.id} value={client.id}>{client.name}</SelectItem>)}
            </SelectContent>
          </Select>

          <Select value={filters.lawyerId} onValueChange={value => set('lawyerId', value)}>
            <SelectTrigger className="h-8 w-[200px] text-sm"><SelectValue placeholder="Advogado" /></SelectTrigger>
            <SelectContent>
              <SelectItem value="all">Todos os advogados</SelectItem>
              {lawyers.map(lawyer => <SelectItem key={lawyer.id} value={lawyer.id}>{lawyer.name}</SelectItem>)}
            </SelectContent>
          </Select>
        </div>
        <p className="text-[11px] text-muted-foreground mt-2">
          O período filtra rentabilidade e produtividade; a carteira e o provisionamento refletem a posição atual.
        </p>
      </CardContent>
    </Card>
  );
}
