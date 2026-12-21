import React from 'react';
import { apiClient } from '@/api/entityClient';
import { useQuery } from '@tanstack/react-query';
import SearchableSelect from '@/components/common/SearchableSelect';

export default function CaseSelect({ value, onChange, clientId, placeholder = 'Buscar processo por título ou nº CNJ...', disabled = false }) {
  const { data: cases = [], isLoading } = useQuery({
    queryKey: ['cases'],
    queryFn: () => apiClient.entities.LegalCase.list('-created_date', 300),
  });

  const scoped = clientId ? cases.filter(c => c.client_id === clientId) : cases;

  const items = scoped.map(legalCase => ({
    value: legalCase.id,
    label: legalCase.title,
    sublabel: [legalCase.cnj_number, legalCase.client_name].filter(Boolean).join(' · '),
  }));

  return (
    <SearchableSelect
      items={items}
      value={value}
      onChange={onChange}
      placeholder={isLoading ? 'Carregando processos...' : placeholder}
      emptyText={clientId ? 'Nenhum processo deste cliente' : 'Nenhum processo encontrado'}
      disabled={disabled || isLoading}
    />
  );
}
