import { useQuery } from '@tanstack/react-query';
import { apiClient } from '@/api/entityClient';

export function useAiProvider() {
  const query = useQuery({
    queryKey: ['ai-provider-config'],
    queryFn: async () => {
      const response = await apiClient.functions.invoke('aiGateway', { task_type: 'config' });
      return response.data;
    },
    staleTime: 60000,
  });

  return {
    config: query.data,
    isLoading: query.isLoading,
    refetch: query.refetch,
  };
}
