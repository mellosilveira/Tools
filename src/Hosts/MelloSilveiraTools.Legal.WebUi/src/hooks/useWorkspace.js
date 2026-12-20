import { useLocation, useNavigate } from 'react-router-dom';
import { useAccessControl } from './useAccessControl';
import { useAuth } from '@/lib/AuthContext';

export const STUDY_ONLY_ROLES = ['admin_estudos', 'estudante'];

export function useWorkspace() {
  const location = useLocation();
  const navigate = useNavigate();
  const { modules } = useAuth();
  const { role, canAccessProfessional, canAccessStudy } = useAccessControl();

  const trainingEnabled = Boolean(modules?.enableTraining);
  const isStudyOnly = STUDY_ONLY_ROLES.includes(role);
  const canStudy = trainingEnabled && canAccessStudy;
  const canLegal = canAccessProfessional && !isStudyOnly;
  const active = trainingEnabled && location.pathname.startsWith('/training') ? 'estudos' : 'juridico';

  const switchWorkspace = (workspace) => {
    if (workspace === active) return;
    if (workspace === 'estudos' && canStudy) navigate('/training');
    if (workspace === 'juridico' && canLegal) navigate('/');
  };

  return { active, canStudy, canLegal, isStudyOnly, trainingEnabled, switchWorkspace };
}
