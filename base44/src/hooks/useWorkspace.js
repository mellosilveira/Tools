import { useLocation, useNavigate } from 'react-router-dom';
import { useAccessControl } from './useAccessControl';

export const STUDY_ONLY_ROLES = ['admin_estudos', 'estudante'];

export function useWorkspace() {
  const location = useLocation();
  const navigate = useNavigate();
  const { role, canAccessProfessional, canAccessStudy } = useAccessControl();

  const isStudyOnly = STUDY_ONLY_ROLES.includes(role);
  const canStudy = canAccessStudy;
  const canLegal = canAccessProfessional && !isStudyOnly;
  const active = location.pathname.startsWith('/training') ? 'estudos' : 'juridico';

  const switchWorkspace = (workspace) => {
    if (workspace === active) return;
    if (workspace === 'estudos' && canStudy) navigate('/training');
    if (workspace === 'juridico' && canLegal) navigate('/');
  };

  return { active, canStudy, canLegal, isStudyOnly, switchWorkspace };
}
