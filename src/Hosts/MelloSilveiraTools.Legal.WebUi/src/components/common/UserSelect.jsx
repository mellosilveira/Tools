import React from 'react';
import { apiClient } from '@/api/entityClient';
import { useQuery } from '@tanstack/react-query';
import { Input } from '@/components/ui/input';
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from '@/components/ui/select';

/**
 * Seletor de usuário. Quando a lista de usuários não está acessível ao perfil,
 * cai para um campo livre de nome/e-mail.
 * onChange(value, user)
 */
export default function UserSelect({ value, onChange, placeholder = 'Selecione o responsável' }) {
  const { data: users = [] } = useQuery({
    queryKey: ['users'],
    queryFn: async () => {
      try {
        return await apiClient.entities.User.list();
      } catch {
        return [];
      }
    },
    staleTime: 60000,
  });

  if (users.length === 0) {
    return (
      <Input
        value={value || ''}
        onChange={(e) => onChange(e.target.value, null)}
        placeholder="Nome ou e-mail do responsável"
      />
    );
  }

  return (
    <Select
      value={value || 'none'}
      onValueChange={(next) => {
        if (next === 'none') return onChange('', null);
        onChange(next, users.find(u => u.id === next) || null);
      }}
    >
      <SelectTrigger><SelectValue placeholder={placeholder} /></SelectTrigger>
      <SelectContent>
        <SelectItem value="none">Sem responsável</SelectItem>
        {users.map(user => (
          <SelectItem key={user.id} value={user.id}>{user.full_name || user.email}</SelectItem>
        ))}
      </SelectContent>
    </Select>
  );
}
