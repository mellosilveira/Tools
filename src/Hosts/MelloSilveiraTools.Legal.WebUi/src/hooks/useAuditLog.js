import { apiClient } from '@/api/entityClient';
import { useQuery } from '@tanstack/react-query';
import { useRef } from 'react';

// Only log sensitive documents (confidencial or restrito)
const SENSITIVE_LEVELS = ['confidencial', 'restrito'];

export function useAuditLog() {
  const { data: currentUser } = useQuery({
    queryKey: ['me'],
    queryFn: () => apiClient.auth.me(),
    staleTime: 60000,
  });

  // Track already-logged views per session to avoid duplicates
  const loggedViews = useRef(new Set());

  const logAction = async (action, document) => {
    if (!SENSITIVE_LEVELS.includes(document.confidentiality)) return;

    // Deduplicate view logs within the same session
    if (action === 'visualização') {
      const key = `${document.id}`;
      if (loggedViews.current.has(key)) return;
      loggedViews.current.add(key);
    }

    await apiClient.entities.AuditLog.create({
      action,
      document_id: document.id,
      document_title: document.title,
      document_confidentiality: document.confidentiality,
      user_id: currentUser?.id || 'unknown',
      user_name: currentUser?.full_name || '',
      user_email: currentUser?.email || '',
      company_id: currentUser?.company_id || '',
    });
  };

  return { logAction };
}
