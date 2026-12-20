import { useQuery } from '@tanstack/react-query';
import { apiClient } from '@/api/entityClient';

const LEVEL_HIERARCHY = ['público', 'interno', 'confidencial', 'restrito'];

const PROFESSIONAL_ROLES = ['admin', 'admin_profissional', 'leitura_profissional', 'profissional', 'gerente', 'convidado'];
const STUDY_ONLY_ROLES = ['admin_estudos', 'estudante'];
const MANAGE_PROFESSIONAL_ROLES = ['admin', 'admin_profissional', 'gerente'];
const MANAGE_STUDY_ROLES = ['admin', 'admin_estudos'];
const FINANCE_FULL_ROLES = ['admin', 'admin_profissional', 'gerente'];
const CRM_ROLES = ['admin', 'admin_profissional', 'gerente', 'profissional'];
const MINUTAS_ROLES = ['admin', 'admin_profissional', 'gerente', 'profissional', 'leitura_profissional'];

export function useAccessControl() {
  const { data: currentUser, isLoading: loadingUser } = useQuery({
    queryKey: ['me'],
    queryFn: () => apiClient.auth.me(),
  });

  const { data: accessRecords = [], isLoading: loadingAccess } = useQuery({
    queryKey: ['access', currentUser?.id],
    queryFn: () => apiClient.entities.UserAccessLevel.filter({ user_id: currentUser.id }),
    enabled: !!currentUser?.id,
  });

  const role = currentUser?.role;
  const isAdmin = role === 'admin';

  const canManageUsers = isAdmin;
  const canAccessProfessional = PROFESSIONAL_ROLES.includes(role);
  const canAccessStudy = isAdmin || STUDY_ONLY_ROLES.includes(role) || currentUser?.can_access_study === true;
  const canManageProfessionalContent = MANAGE_PROFESSIONAL_ROLES.includes(role);
  const canManageStudyContent = MANAGE_STUDY_ROLES.includes(role);
  const canDeleteProfessional = ['admin', 'admin_profissional'].includes(role);
  const canDeleteStudy = ['admin', 'admin_estudos'].includes(role);
  const canCreateDocument = ['admin', 'admin_profissional', 'gerente', 'profissional'].includes(role);
  const canManageFinance = FINANCE_FULL_ROLES.includes(role);
  const canAccessFinance = canManageFinance || role === 'profissional';
  const canAccessCrm = CRM_ROLES.includes(role);
  const canAccessMinutas = MINUTAS_ROLES.includes(role);
  const canAccessTasks = ['admin', 'admin_profissional', 'gerente', 'profissional', 'leitura_profissional'].includes(role);
  const canAccessReports = MANAGE_PROFESSIONAL_ROLES.includes(role);

  const allowedLevels = isAdmin
    ? ['público', 'interno', 'confidencial', 'restrito']
    : (currentUser?.allowed_levels?.length ? currentUser.allowed_levels : (accessRecords[0]?.access_levels ?? ['público', 'interno']));

  const canAccess = (confidentialityLevel) => allowedLevels.includes(confidentialityLevel);

  const filterDocuments = (documents) => documents.filter(doc => canAccess(doc.confidentiality));

  const maxLevel = allowedLevels.reduce((max, level) => {
    const maxIdx = LEVEL_HIERARCHY.indexOf(max);
    const levelIdx = LEVEL_HIERARCHY.indexOf(level);
    return levelIdx > maxIdx ? level : max;
  }, 'público');

  return {
    currentUser,
    role,
    isAdmin,
    canManageUsers,
    canAccessProfessional,
    canAccessStudy,
    canManageProfessionalContent,
    canManageStudyContent,
    canDeleteProfessional,
    canDeleteStudy,
    canCreateDocument,
    canManageFinance,
    canAccessFinance,
    canAccessCrm,
    canAccessMinutas,
    canAccessTasks,
    canAccessReports,
    allowedLevels,
    canAccess,
    filterDocuments,
    maxLevel,
    isLoading: loadingUser || loadingAccess,
  };
}
