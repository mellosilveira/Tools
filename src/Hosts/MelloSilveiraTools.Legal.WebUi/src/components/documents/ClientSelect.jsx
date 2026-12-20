import React from 'react';
import { apiClient } from '@/api/entityClient';
import { useQuery } from '@tanstack/react-query';
import SearchableSelect from '@/components/common/SearchableSelect';

export default function ClientSelect({ value, onChange, placeholder = 'Buscar cliente por nome, CPF ou CNPJ...', disabled = false }) {
  const { data: clients = [], isLoading } = useQuery({
    queryKey: ['clients'],
    queryFn: () => apiClient.entities.Client.list('name', 300),
  });

  const items = clients.map(client => ({
    value: client.id,
    label: client.name,
    sublabel: [client.document_number, client.email].filter(Boolean).join(' · '),
  }));

  return (
    <SearchableSelect
      items={items}
      value={value}
      onChange={onChange}
      placeholder={isLoading ? 'Carregando clientes...' : placeholder}
      emptyText="Nenhum cliente encontrado"
      disabled={disabled || isLoading}
    />
  );
}
