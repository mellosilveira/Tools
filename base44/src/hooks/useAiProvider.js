import { useQuery } from '@tanstack/react-query';
import { base44 } from '@/api/base44Client';

export function useAiProvider() {
  const query = useQuery({
    queryKey: ['ai-provider-config'],
    queryFn: async () => {
      const response = await base44.functions.invoke('aiGateway', { task_type: 'config' });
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
